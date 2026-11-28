# AGENTS.md

给在这个仓库里干活的 agent 看的短口径。人看的说明在 `README.md`。

## 截图

- 调试截图不进仓库。临时验证图落 `_shots/`、`_captures/` 或 `Assets/Screenshots/`，三处已 gitignore。
- 版本状态图放 `docs/screenshots/`，命名 `vX.Y-描述.png`；每个版本 1～2 张，单张压到 100 KB 内。
- 发版说明里的图优先挂 GitHub Release 附件，不塞进 commit。
- 细节见 `docs/screenshots/README.md`。

## 发版

版本号变更、打标签、推送远端，必须等 哲斯特牛牛 明确指令，不得自行决定。
流程走 `tools/bump-version.ps1`；改它要保留 UTF-8 BOM，版本文件本身无 BOM、LF。

## 环境

Unity 2021.3.10f1c2。改完 C# 回 Unity 编译一次，看 Console 再下结论。
