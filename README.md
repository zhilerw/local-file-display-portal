# 本地文件展示门户

版本：`1.0.0`

本地文件展示门户是一个面向本机目录的只读展示工具。它会把文件名、相对路径、大小、类型和修改时间整理为可搜索的档案界面，并按需提供文本、图片、音视频与 PDF 预览。

默认索引目录为 `E:\FILE`，也可以通过 `FILE_PORTAL_ROOT` 指定其他本地目录。

## 功能特点

- 只读索引本地目录，不修改源文件。
- 支持按关键词、分类、类型和顶层目录筛选文件。
- 支持文本、图片、音频、视频与 PDF 的安全预览。
- 自动折叠虚拟环境、依赖缓存、IDE 元数据和构建产物，让作品内容优先呈现。
- 本地服务默认只绑定 `127.0.0.1`。

## 桌面管理器

如果根目录中包含已编译的 `Local File Display Portal Manager.exe`，可以直接双击启动。管理器可完成：

- 启动、打开、重启或停止门户。
- 刷新本地文件索引，并显示文件数、目录数、空间占用和索引时间。
- 查看运行日志、端口状态、Node.js 环境以及项目健康状态。
- 设置本地端口、自动打开浏览器和随管理器启动门户。

管理器的设置与日志只保存在当前项目的 `.portal-manager` 目录中，不会写入被展示的源目录。

如需重新编译管理器，可运行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\manager\build-manager.ps1"
```

## PowerShell 启动方式

在 PowerShell 中进入本项目目录，然后运行：

```powershell
powershell -ExecutionPolicy Bypass -File ".\scripts\start-portal.ps1"
```

启动完成后，在浏览器访问：

```text
http://127.0.0.1:3000
```

按 `Ctrl+C` 可停止门户。每次启动时都会重新生成文件索引，因此源目录中的新增内容会自动出现在门户中。

## 常用命令

```powershell
npm install
npm run catalog
npm run portal:dev
npm run portal:build
npm test
```

如需使用其他源目录，可在当前终端临时设置：

```powershell
$env:FILE_PORTAL_ROOT = "D:\你的目录"
npm run catalog
```

## 只读边界

- 不在源目录中创建索引、缓存或缩略图。
- 不提供编辑、上传、重命名、移动或删除接口。
- 本地文件接口仅支持 `GET` 和 `HEAD`，并校验所有路径都位于源目录内。
- HTML 默认按源码文本展示；可执行文件和压缩包不会在页面中自动运行或解压。
- 索引与门户文件仅写入当前项目目录。

## GitHub 上传说明

本仓库已排除 `node_modules`、`.next`、`dist`、`.portal-manager`、本地索引 JSON、日志、缓存和 Codex/OpenAI 工作元数据。`public/file-index.json` 与 `public/file-index-state.json` 会包含你的本地路径和文件清单，默认不应上传到公开仓库。

更详细的网页端上传步骤见 [GITHUB_UPLOAD.md](./GITHUB_UPLOAD.md)。
