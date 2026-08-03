# GitHub 手动上传指南

项目名称：`本地文件展示门户`

版本：`1.0.0`

## 推荐做法

1. 在 GitHub 个人主页点击 `New repository`。
2. Repository name 可填写 `local-file-display-portal`。
3. Description 可填写 `本地文件展示门户：只读索引、搜索和预览本机目录文件。`
4. 选择 `Public` 或 `Private`。
5. 不勾选 `Add a README file`、`.gitignore` 或 `license`，因为本项目已经包含 README 和 .gitignore。
6. 创建仓库后，按 GitHub 页面给出的 `push an existing repository` 命令操作。

## 本机命令

在项目目录 `E:\Codex file` 中执行：

```powershell
git init
git add .
git commit -m "Release 1.0.0"
git branch -M main
git remote add origin https://github.com/你的用户名/local-file-display-portal.git
git push -u origin main
```

如果你的 GitHub 仓库地址不同，把最后两行里的 URL 换成 GitHub 页面显示的地址即可。

## 上传前检查

```powershell
git status --short
git check-ignore -v public/file-index.json public/file-index-state.json "Local File Display Portal Manager.exe"
```

确认 `public/file-index.json`、`public/file-index-state.json` 和根目录已编译 exe 被忽略后再提交。索引文件包含本地文件清单，不适合上传到公开仓库；exe 可在需要发布 Release 时单独上传。
