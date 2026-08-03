import { createReadStream } from "node:fs";
import { open, readFile, realpath, stat } from "node:fs/promises";
import path from "node:path";
import { Readable } from "node:stream";
import type { NextRequest } from "next/server";

export const runtime = "nodejs";
export const dynamic = "force-dynamic";

const INDEX_PATH = path.join(process.cwd(), "public", "file-index.json");
const TEXT_LIMIT = 256 * 1024;
let cachedIndexMtime = -1;
let cachedSourceRoot = "";

const mimeTypes: Record<string, string> = {
  jpg: "image/jpeg", jpeg: "image/jpeg", png: "image/png", gif: "image/gif", webp: "image/webp", bmp: "image/bmp",
  svg: "image/svg+xml", ico: "image/x-icon", pdf: "application/pdf", mp4: "video/mp4", webm: "video/webm",
  mov: "video/quicktime", m4v: "video/x-m4v", mp3: "audio/mpeg", wav: "audio/wav", m4a: "audio/mp4",
  flac: "audio/flac", txt: "text/plain; charset=utf-8", md: "text/plain; charset=utf-8", csv: "text/plain; charset=utf-8",
};

const inlineTypes = new Set(["jpg", "jpeg", "png", "gif", "webp", "bmp", "svg", "ico", "pdf", "mp4", "webm", "mov", "m4v", "mp3", "wav", "m4a", "flac"]);

function errorResponse(message: string, status: number) {
  return Response.json({ error: message }, { status, headers: { "Cache-Control": "no-store" } });
}

async function resolveIndexedSourceRoot() {
  const indexStats = await stat(INDEX_PATH);
  if (indexStats.mtimeMs === cachedIndexMtime) {
    if (!cachedSourceRoot) throw new Error("NO_SOURCE");
    return cachedSourceRoot;
  }

  const catalog = JSON.parse(await readFile(INDEX_PATH, "utf8")) as {
    selected?: boolean;
    source?: { root?: unknown };
  };
  const configuredRoot = catalog.selected === false ? "" : catalog.source?.root;
  if (typeof configuredRoot !== "string" || !configuredRoot.trim()) {
    cachedIndexMtime = indexStats.mtimeMs;
    cachedSourceRoot = "";
    throw new Error("NO_SOURCE");
  }

  const rootReal = await realpath(path.resolve(configuredRoot));
  const rootStats = await stat(rootReal);
  if (!rootStats.isDirectory()) throw new Error("NO_SOURCE");
  cachedIndexMtime = indexStats.mtimeMs;
  cachedSourceRoot = rootReal;
  return rootReal;
}

async function resolveSafeFile(relativePath: string) {
  if (!relativePath || relativePath.includes("\0") || path.isAbsolute(relativePath)) {
    throw new Error("INVALID_PATH");
  }

  const rootReal = await resolveIndexedSourceRoot();
  const candidate = path.resolve(rootReal, relativePath.replaceAll("/", path.sep));
  const relation = path.relative(rootReal, candidate);
  if (!relation || relation.startsWith(`..${path.sep}`) || relation === ".." || path.isAbsolute(relation)) {
    throw new Error("OUTSIDE_ROOT");
  }

  const targetReal = await realpath(candidate);
  const realRelation = path.relative(rootReal, targetReal);
  if (realRelation.startsWith(`..${path.sep}`) || realRelation === ".." || path.isAbsolute(realRelation)) {
    throw new Error("OUTSIDE_ROOT");
  }

  const fileStats = await stat(targetReal);
  if (!fileStats.isFile()) throw new Error("NOT_FILE");
  return { targetReal, fileStats };
}

async function decodeText(buffer: Buffer) {
  const utf8 = new TextDecoder("utf-8").decode(buffer);
  const replacements = (utf8.match(/�/g) || []).length;
  if (replacements <= Math.max(2, buffer.length / 400)) return { content: utf8, encoding: "UTF-8" };
  try {
    return { content: new TextDecoder("gb18030").decode(buffer), encoding: "GB18030" };
  } catch {
    return { content: utf8, encoding: "UTF-8" };
  }
}

async function handleRequest(request: NextRequest, headOnly = false) {
  const relativePath = request.nextUrl.searchParams.get("path") || "";
  const mode = request.nextUrl.searchParams.get("mode");

  try {
    const { targetReal, fileStats } = await resolveSafeFile(relativePath);
    const extension = path.extname(targetReal).slice(1).toLowerCase();

    if (mode === "text") {
      const handle = await open(targetReal, "r");
      try {
        const length = Math.min(fileStats.size, TEXT_LIMIT);
        const buffer = Buffer.alloc(length);
        const { bytesRead } = await handle.read(buffer, 0, length, 0);
        const sample = buffer.subarray(0, bytesRead);
        if (sample.includes(0)) return errorResponse("该文件包含二进制内容，无法作为文本预览。", 415);
        const decoded = await decodeText(sample);
        return Response.json({ ...decoded, truncated: fileStats.size > bytesRead, bytesRead }, {
          headers: { "Cache-Control": "no-store", "X-Portal-Access": "read-only" },
        });
      } finally {
        await handle.close();
      }
    }

    const rangeHeader = request.headers.get("range");
    let start = 0;
    let end = Math.max(0, fileStats.size - 1);
    let status = 200;

    if (rangeHeader && fileStats.size > 0) {
      const match = /^bytes=(\d*)-(\d*)$/.exec(rangeHeader.trim());
      if (!match) return new Response(null, { status: 416, headers: { "Content-Range": `bytes */${fileStats.size}` } });
      start = match[1] ? Number(match[1]) : 0;
      end = match[2] ? Number(match[2]) : fileStats.size - 1;
      if (!Number.isSafeInteger(start) || !Number.isSafeInteger(end) || start < 0 || end < start || start >= fileStats.size) {
        return new Response(null, { status: 416, headers: { "Content-Range": `bytes */${fileStats.size}` } });
      }
      end = Math.min(end, fileStats.size - 1);
      status = 206;
    }

    const contentLength = fileStats.size === 0 ? 0 : end - start + 1;
    const filename = path.basename(targetReal);
    const disposition = inlineTypes.has(extension) ? "inline" : "attachment";
    const headers = new Headers({
      "Accept-Ranges": "bytes",
      "Cache-Control": "no-store",
      "Content-Length": String(contentLength),
      "Content-Type": mimeTypes[extension] || "application/octet-stream",
      "Content-Disposition": `${disposition}; filename*=UTF-8''${encodeURIComponent(filename)}`,
      "Content-Security-Policy": "sandbox; default-src 'none'; style-src 'unsafe-inline'; img-src data: blob:; media-src 'self'",
      "X-Content-Type-Options": "nosniff",
      "X-Portal-Access": "read-only",
    });
    if (status === 206) headers.set("Content-Range", `bytes ${start}-${end}/${fileStats.size}`);
    if (headOnly || fileStats.size === 0) return new Response(null, { status, headers });

    const stream = createReadStream(targetReal, { start, end });
    return new Response(Readable.toWeb(stream) as ReadableStream, { status, headers });
  } catch (error) {
    const code = error instanceof Error ? error.message : "UNKNOWN";
    if (code === "NO_SOURCE") return errorResponse("尚未选择索引目录。", 409);
    if (["INVALID_PATH", "OUTSIDE_ROOT"].includes(code)) return errorResponse("路径无效或超出只读源目录。", 400);
    if (code === "NOT_FILE") return errorResponse("目标不是可预览文件。", 400);
    if ((error as NodeJS.ErrnoException)?.code === "ENOENT") return errorResponse("源文件已移动或当前不可访问。", 404);
    return errorResponse("读取文件时发生错误。", 500);
  }
}

export async function GET(request: NextRequest) {
  return handleRequest(request, false);
}

export async function HEAD(request: NextRequest) {
  return handleRequest(request, true);
}
