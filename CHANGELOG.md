# 更新日志

本文件由 [release-please](https://github.com/googleapis/release-please) 根据 Conventional Commits 自动生成，请勿手动编辑。版本号遵循 [语义化版本 2.0.0](https://semver.org/lang/zh-CN/)。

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
