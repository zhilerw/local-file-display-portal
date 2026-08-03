import { lstat, mkdir, readdir, rename, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const projectRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const sourceRoot = path.resolve(process.env.FILE_PORTAL_ROOT || "E:\\FILE");
const outputFile = process.env.FILE_PORTAL_OUTPUT
  ? path.resolve(process.env.FILE_PORTAL_OUTPUT)
  : path.join(projectRoot, "public", "file-index.json");
const stateOutputFile = process.env.FILE_PORTAL_STATE_OUTPUT
  ? path.resolve(process.env.FILE_PORTAL_STATE_OUTPUT)
  : path.join(path.dirname(outputFile), "file-index-state.json");
const resetIndex = process.argv.includes("--reset") || process.env.FILE_PORTAL_RESET === "1";

async function writeJsonAtomically(file, value) {
  await mkdir(path.dirname(file), { recursive: true });
  const temporaryOutput = `${file}.${process.pid}.tmp`;
  await writeFile(temporaryOutput, JSON.stringify(value), "utf8");
  await rename(temporaryOutput, file);
}

async function writeCatalog(payload) {
  await writeJsonAtomically(outputFile, payload);
  await writeJsonAtomically(stateOutputFile, {
    version: payload.version,
    generatedAt: payload.generatedAt,
    selected: payload.selected,
    source: payload.source,
    summary: payload.summary,
  });
}

const technicalSegments = new Set([
  ".venv",
  "venv",
  "site-packages",
  "__pycache__",
  ".m2",
  "target",
  "cmake-build-debug",
  "build",
  "dist",
  "jdk-17",
  ".idea",
  ".vscode",
]);

const typeGroups = {
  code: new Set([
    "c", "cc", "cpp", "cxx", "h", "hpp", "java", "py", "pyi", "pyx", "pxd", "pxi",
    "js", "jsx", "ts", "tsx", "html", "htm", "css", "scss", "less", "vue", "sql", "sh",
    "ps1", "bat", "cmd", "xml", "json", "yaml", "yml", "toml", "ini", "properties",
  ]),
  document: new Set(["pdf", "doc", "docx", "xls", "xlsx", "ppt", "pptx", "txt", "md", "rtf", "csv"]),
  image: new Set(["jpg", "jpeg", "png", "gif", "webp", "bmp", "svg", "ico", "tif", "tiff"]),
  video: new Set(["mp4", "webm", "mov", "m4v", "avi", "mkv", "ogg"]),
  audio: new Set(["mp3", "wav", "m4a", "aac", "flac", "oga"]),
  archive: new Set(["zip", "rar", "7z", "tar", "gz", "bz2", "xz", "jar", "war"]),
  data: new Set(["db", "sqlite", "sqlite3", "csv", "tsv", "json", "xml", "yaml", "yml"]),
  project: new Set(["topo", "pdsprj", "pdsbak", "iml", "sln", "vcxproj", "classpath", "project"]),
  binary: new Set(["exe", "dll", "pyd", "pyc", "class", "jmod", "bin", "so", "dylib"]),
};

const textPreview = new Set([
  ...typeGroups.code,
  "txt", "md", "csv", "tsv", "log", "gitignore", "gitattributes", "editorconfig", "pom",
  "repositories", "sha1", "po", "cfg", "conf", "env", "dockerfile", "license",
]);

function fileType(ext) {
  if (typeGroups.image.has(ext)) return "image";
  if (typeGroups.video.has(ext)) return "video";
  if (typeGroups.audio.has(ext)) return "audio";
  if (typeGroups.code.has(ext)) return "code";
  if (typeGroups.document.has(ext)) return "document";
  if (typeGroups.archive.has(ext)) return "archive";
  if (typeGroups.data.has(ext)) return "data";
  if (typeGroups.project.has(ext)) return "project";
  if (typeGroups.binary.has(ext)) return "binary";
  return "other";
}

function previewType(ext, type) {
  if (ext === "pdf") return "pdf";
  if (type === "image" || type === "video" || type === "audio") return type;
  if (textPreview.has(ext)) return "text";
  return "none";
}

function categoryFor(topLevel) {
  if (/^C-code/i.test(topLevel)) return "cpp";
  if (/^Java-code/i.test(topLevel)) return "java";
  if (/^Python-code/i.test(topLevel)) return "python";
  if (/^(HTMLwork|Web-code)$/i.test(topLevel)) return "web";
  if (/^eNSP$/i.test(topLevel)) return "network";
  if (/^MySQL$/i.test(topLevel)) return "database";
  if (/^Proteus file$/i.test(topLevel)) return "electronics";
  if (/^lab-equipment-reservation-system/i.test(topLevel)) return "featured";
  if (/^\.vscode$/i.test(topLevel)) return "config";
  return "media";
}

function toolFor(topLevel) {
  const match = topLevel.match(/\(([^)]+)\)$/);
  if (match) return match[1].replace(/^vscode$/i, "VS Code").replace(/^PyCharm$/i, "PyCharm");
  if (topLevel === "eNSP") return "eNSP";
  if (topLevel === "MySQL") return "MySQL";
  if (topLevel === "Proteus file") return "Proteus";
  if (topLevel.startsWith("lab-equipment")) return "Maven";
  return "";
}

function isTechnical(relativePath, isFile) {
  const segments = relativePath.split("/");
  const directorySegments = isFile ? segments.slice(0, -1) : segments;
  return directorySegments.some((segment) => technicalSegments.has(segment.toLowerCase()));
}

const files = [];
const directories = [];
const errors = [];

async function walk(absoluteDirectory, relativeDirectory = "") {
  let entries;
  try {
    entries = await readdir(absoluteDirectory, { withFileTypes: true });
  } catch (error) {
    errors.push({ path: relativeDirectory || ".", message: error.message });
    return;
  }

  entries.sort((a, b) => a.name.localeCompare(b.name, "zh-CN", { numeric: true, sensitivity: "base" }));

  for (const entry of entries) {
    const absolutePath = path.join(absoluteDirectory, entry.name);
    const relativePath = relativeDirectory ? `${relativeDirectory}/${entry.name}` : entry.name;
    let stats;

    try {
      stats = await lstat(absolutePath);
    } catch (error) {
      errors.push({ path: relativePath, message: error.message });
      continue;
    }

    if (stats.isSymbolicLink()) {
      directories.push({ p: relativePath, n: entry.name, m: stats.mtime.toISOString(), x: 1, l: 1 });
      continue;
    }

    if (stats.isDirectory()) {
      directories.push({
        p: relativePath,
        n: entry.name,
        m: stats.mtime.toISOString(),
        x: isTechnical(relativePath, false) ? 1 : 0,
      });
      await walk(absolutePath, relativePath);
      continue;
    }

    if (!stats.isFile()) continue;

    const rawExtension = path.extname(entry.name).slice(1).toLowerCase();
    const extension = rawExtension || (entry.name.startsWith(".") ? entry.name.slice(1).toLowerCase() : "");
    const topLevel = relativePath.split("/")[0];
    const type = fileType(extension);

    files.push({
      p: relativePath,
      n: entry.name,
      e: extension,
      s: stats.size,
      m: stats.mtime.toISOString(),
      c: categoryFor(topLevel),
      t: type,
      v: previewType(extension, type),
      x: isTechnical(relativePath, true) ? 1 : 0,
      o: toolFor(topLevel),
    });
  }
}

if (resetIndex) {
  const generatedAt = new Date().toISOString();
  const emptyPayload = {
    version: 2,
    generatedAt,
    selected: false,
    source: { label: "未选择目录", root: "" },
    summary: { files: 0, folders: 0, bytes: 0, coreFiles: 0, coreBytes: 0, errors: 0 },
    categories: {},
    topLevel: {},
    extensions: [],
    files: [],
    directories: [],
    errors: [],
  };
  await writeCatalog(emptyPayload);
  console.log(JSON.stringify({ reset: true, outputFile, stateOutputFile }, null, 2));
} else {
const rootStats = await lstat(sourceRoot);
if (!rootStats.isDirectory()) {
  throw new Error(`Source is not a directory: ${sourceRoot}`);
}

await walk(sourceRoot);

const bytes = files.reduce((sum, file) => sum + file.s, 0);
const coreFiles = files.filter((file) => !file.x);
const categories = {};
const extensions = {};
const topLevel = {};

for (const file of files) {
  categories[file.c] ??= { files: 0, coreFiles: 0, bytes: 0 };
  categories[file.c].files += 1;
  categories[file.c].coreFiles += file.x ? 0 : 1;
  categories[file.c].bytes += file.s;

  const extensionKey = file.e || "(无扩展名)";
  extensions[extensionKey] ??= { files: 0, bytes: 0 };
  extensions[extensionKey].files += 1;
  extensions[extensionKey].bytes += file.s;

  const topName = file.p.split("/")[0];
  topLevel[topName] ??= { files: 0, coreFiles: 0, bytes: 0, modified: file.m };
  topLevel[topName].files += 1;
  topLevel[topName].coreFiles += file.x ? 0 : 1;
  topLevel[topName].bytes += file.s;
  if (file.m > topLevel[topName].modified) topLevel[topName].modified = file.m;
}

for (const directory of directories.filter((item) => !item.p.includes("/"))) {
  topLevel[directory.n] ??= { files: 0, coreFiles: 0, bytes: 0, modified: directory.m };
}

const payload = {
  version: 2,
  generatedAt: new Date().toISOString(),
  selected: true,
  source: { label: path.basename(sourceRoot) || sourceRoot, root: sourceRoot },
  summary: {
    files: files.length,
    folders: directories.length,
    bytes,
    coreFiles: coreFiles.length,
    coreBytes: coreFiles.reduce((sum, file) => sum + file.s, 0),
    errors: errors.length,
  },
  categories,
  topLevel,
  extensions: Object.entries(extensions)
    .map(([extension, value]) => ({ extension, ...value }))
    .sort((a, b) => b.files - a.files),
  files,
  directories,
  errors,
};

await writeCatalog(payload);

console.log(JSON.stringify({
  sourceRoot,
  outputFile,
  files: files.length,
  folders: directories.length,
  coreFiles: coreFiles.length,
  bytes,
  errors: errors.length,
}, null, 2));
}
