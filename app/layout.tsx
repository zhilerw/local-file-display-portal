import type { Metadata } from "next";
import { headers } from "next/headers";
import "./globals.css";

export async function generateMetadata(): Promise<Metadata> {
  const requestHeaders = await headers();
  const host = requestHeaders.get("x-forwarded-host") || requestHeaders.get("host") || "127.0.0.1:3000";
  const protocol = requestHeaders.get("x-forwarded-proto") || "http";
  const imageUrl = new URL("/og.png", `${protocol}://${host}`).toString();

  return {
    title: "本地文件展示门户",
    description: "本地文件展示门户 v1.0.0，用于只读索引、搜索和预览所选目录中的文件。",
    openGraph: {
      title: "本地文件展示门户",
      description: "把本地文件整理成清晰可搜索、可预览的只读展示门户。",
      type: "website",
      locale: "zh_CN",
      images: [{ url: imageUrl, width: 1672, height: 941, alt: "Local File Display Portal" }],
    },
    twitter: {
      card: "summary_large_image",
      title: "本地文件展示门户",
      description: "本地文件展示门户 v1.0.0",
      images: [imageUrl],
    },
  };
}

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="zh-CN">
      <body>{children}</body>
    </html>
  );
}
