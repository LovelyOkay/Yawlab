# 更新日志

本文件由 [release-please](https://github.com/googleapis/release-please) 根据 Conventional Commits 自动生成，请勿手动编辑。版本号遵循 [语义化版本 2.0.0](https://semver.org/lang/zh-CN/)。

## [2.3.0](https://github.com/LovelyOkay/Yawlab/compare/v2.2.0...v2.3.0) (2026-12-10)


### 新功能

* **ui:** 按修订版设计稿调整标定、换算、游戏库与设置页面 ([56af6b3](https://github.com/LovelyOkay/Yawlab/commit/56af6b3f40c2422b4e8c07017196a6559ff8d370))
* **ui:** 数字与公式改用内置 Maple Mono 字体 ([7e8d526](https://github.com/LovelyOkay/Yawlab/commit/7e8d5265b9968c268edafe6aded617ffcdaeeb95))
* **ui:** 界面重做为 Fluent 2，标定改为四步流程并支持中英文 ([c8676bc](https://github.com/LovelyOkay/Yawlab/commit/c8676bce1732778e9a5f6e83801f9a4f5dc78f95))
* **ui:** 补回 main 版界面中的信息与操作 ([ea7b565](https://github.com/LovelyOkay/Yawlab/commit/ea7b565366512d60c4394f573a598697688bde51))

## [2.2.0](https://github.com/LovelyOkay/Yawlab/compare/v2.1.0...v2.2.0) (2026-12-07)


### 新功能

* **measure:** 改为固定帧节拍并增加标定前提示 ([8950b42](https://github.com/LovelyOkay/Yawlab/commit/8950b42e0c778ab2dfd5127ef590da5902ac9c7e))

## [2.1.0](https://github.com/LovelyOkay/Yawlab/compare/v2.0.0...v2.1.0) (2026-12-07)


### 新功能

* **ui:** 重构为 Fluent 2 侧边导航界面 ([3f7d127](https://github.com/LovelyOkay/Yawlab/commit/3f7d1278920b4fe68b5022faa79a1c0f7b037d07))

## [2.0.0](https://github.com/LovelyOkay/Yawlab/compare/v1.1.0...v2.0.0) (2026-12-07)


### ⚠ BREAKING CHANGES

* 运行环境从 .NET Framework 4.8 改为 .NET 10。普通包需要安装 .NET 10 桌面运行时，不想安装可下载 -selfcontained 自包含包；发布包文件名 从 YawLab-<版本>-portable.zip 改为 YawLab-<版本>-win-x64.zip 与 YawLab-<版本>-win-x64-selfcontained.zip。数据文件格式不变。

### 构建

* 迁移到 .NET 10 SDK 项目，自测改为 xUnit ([50c83f9](https://github.com/LovelyOkay/Yawlab/commit/50c83f97f037bf6ab7efc8947775c71b31542164))

## 1.1.0 (2026-12-07)

v1.1.0 及更早版本的说明见 [docs/RELEASE_NOTES.md](docs/RELEASE_NOTES.md)。
