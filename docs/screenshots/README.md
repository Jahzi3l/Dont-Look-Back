# 截图归档

这里只放**版本状态图**：每个版本 1～2 张，用来记录 vX.Y 长什么样。

调试过程中随手截的图不要放这里，也不进仓库 —— 它们通常落在 `_shots/` 或
`Assets/Screenshots/`，两处都已被 `.gitignore` 排除。

## 命名

```
vX.Y-简短描述.png      例：v4.2-hud.png、v5.1-vision-cone.png
```

没有对应版号的通用功能图，用描述名，别硬套版号：

```
portal-view.png
stamina-hud.png
```

## 压缩

PNG 单张建议控制在 100 KB 以内。超过就转 JPEG（质量 85）或 WebP。
git 对二进制没有增量存储，每张图都会完整地留在历史里。

## 发版说明里的图

优先把截图拖进 GitHub Release 的描述里，GitHub 会挂到 CDN，
仓库体积不涨，页面上照样能看。只有 README / 文档里需要长期展示的图，
才复制一份到这里并提交。
