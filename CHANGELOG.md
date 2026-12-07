# 更新日志

本文件由 [release-please](https://github.com/googleapis/release-please) 根据 Conventional Commits 自动生成，请勿手动编辑。版本号遵循 [语义化版本 2.0.0](https://semver.org/lang/zh-CN/)。

## [2.0.0](https://github.com/LovelyOkay/Yawlab/compare/v1.1.0...v2.0.0) (2026-12-07)


### ⚠ BREAKING CHANGES

* 运行环境从 .NET Framework 4.8 改为 .NET 10。普通包需要安装 .NET 10 桌面运行时，不想安装可下载 -selfcontained 自包含包；发布包文件名 从 YawLab-<版本>-portable.zip 改为 YawLab-<版本>-win-x64.zip 与 YawLab-<版本>-win-x64-selfcontained.zip。数据文件格式不变。

### 构建

* 迁移到 .NET 10 SDK 项目，自测改为 xUnit ([50c83f9](https://github.com/LovelyOkay/Yawlab/commit/50c83f97f037bf6ab7efc8947775c71b31542164))

## 1.1.0 (2026-12-07)

v1.1.0 及更早版本的说明见 [docs/RELEASE_NOTES.md](docs/RELEASE_NOTES.md)。
