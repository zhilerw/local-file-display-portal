import { NextResponse } from "next/server";

const payload = {
  app: "file-portal",
  status: "ok",
  access: "read-only",
};

export async function GET() {
  return NextResponse.json(payload, {
    headers: {
      "Cache-Control": "no-store, max-age=0",
    },
  });
}

export async function HEAD() {
  return new NextResponse(null, {
    status: 200,
    headers: {
      "Cache-Control": "no-store, max-age=0",
      "X-File-Portal": "file-portal",
    },
  });
}
