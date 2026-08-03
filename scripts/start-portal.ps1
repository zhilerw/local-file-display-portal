$ErrorActionPreference = "Stop"

$portalRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $portalRoot

$bundledNode = Join-Path $env:USERPROFILE ".cache\codex-runtimes\codex-primary-runtime\dependencies\node\bin\node.exe"
$nodeCommand = $null

if (Test-Path -LiteralPath $bundledNode -PathType Leaf) {
  $nodeCommand = $bundledNode
} else {
  $discoveredNode = Get-Command node -ErrorAction SilentlyContinue
  if ($discoveredNode) {
    $nodeCommand = $discoveredNode.Source
  }
}

if (-not $nodeCommand) {
  throw "未找到 Node.js。请先安装 Node.js 20 或更高版本。"
}

$sourceRoot = if ($env:FILE_PORTAL_ROOT) { $env:FILE_PORTAL_ROOT } else { "E:\FILE" }
if (-not (Test-Path -LiteralPath $sourceRoot -PathType Container)) {
  throw "找不到只读源目录：$sourceRoot"
}

Write-Host ""
Write-Host "正在只读扫描 $sourceRoot ..." -ForegroundColor Cyan
& $nodeCommand "scripts\generate-file-index.mjs"
if ($LASTEXITCODE -ne 0) {
  throw "文件索引生成失败。"
}

Write-Host ""
Write-Host "FILE 门户已准备好：" -ForegroundColor Green
Write-Host "http://127.0.0.1:3000" -ForegroundColor Yellow
Write-Host "按 Ctrl+C 停止门户。" -ForegroundColor DarkGray
Write-Host ""

& $nodeCommand "node_modules\next\dist\bin\next" dev -H 127.0.0.1
