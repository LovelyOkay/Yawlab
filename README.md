# YawLab · FPS 腰射 yaw 实测与灵敏度换算

[![build](https://github.com/LovelyOkay/YawLab/actions/workflows/build.yml/badge.svg)](https://github.com/LovelyOkay/YawLab/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/LovelyOkay/YawLab?label=release)](https://github.com/LovelyOkay/YawLab/releases/latest)
[![license](https://img.shields.io/github/license/LovelyOkay/YawLab)](LICENSE)
[![platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-2ea44f)](#运行要求)

> **下载免安装版**：[GitHub Releases](https://github.com/LovelyOkay/YawLab/releases/latest) → `YawLab-<版本>-win-x64.zip`（约 60 MB，自带 .NET 运行时）。解压即用，不需要安装任何运行时。

YawLab 是一个 Windows 本地小工具：用 **SendInput 相对鼠标位移** 替你在游戏训练场里转一整圈，你只需要盯着准星、按 F7/F8 加减，直到准星回到起点；工具据此算出这个游戏的 **yaw（°/count）** 和 **cm/360**，再换算到另一个游戏。

它参考 KovaaK's SensitivityMatcher 的“软件替人转、人眼看结果”的标定思路，但不读取游戏内存、不注入进程、不修改游戏文件。

> **只建议在训练场/靶场使用。** 合成鼠标输入在原理上仍可能被反作弊识别为“非物理输入”；不要在对局、排位或任何有真人对抗的场景里使用。

![标定页](screenshots/calibrate.png)

## 功能

界面采用 Windows 11 Fluent 2 风格（WPF-UI），左侧导航分为 **标定 / 换算 / 游戏库 / 设置**，标题栏搜索框（`Ctrl+K`）可直接跳转到页面、命令或游戏。界面支持简体中文和英文，默认跟随 Windows 显示语言，可在设置中切换；支持浅色、深色和跟随系统主题。

- **标定（四步流程）**
  1. **准备**：选择游戏（或输入新名称）、填写 DPI 和游戏内腰射灵敏度；“方向与步长”中可设置转动方向、初始步长、验证圈数和步长减半。页面会检查鼠标加速、Raw Input 和热键是否就绪。
  2. **试转微调**：按 `F6` 发送一圈；准星没回正按 `F7`（▲ 增加），转过头按 `F8`（▼ 减少），每次调整后自动重新试转，方向反转时步长减半（50 → 25 → 12 → … → 1）。试转记录用 ▲/▼ 标出每次判断。`F9` 连续验证多圈，`F10` 重置本轮。
  3. **记录样本**：记录多组样本，显示样本数、平均 yaw、平均 cm/360、σ count 和稳定度评估；可逐条删除或清空样本。
  4. **保存与换算**：存为自定义游戏预设，并直接列出其他游戏的等效灵敏度。
  - **手动录制**：`F4` 开始/停止，自己用鼠标转一圈回正，作为初始值。
- **换算**
  - 源游戏/目标游戏、源/目标 DPI、腰射灵敏度、开镜（ADS）倍率分别填写，自动换算并对比 cm/360；结果旁直接显示两侧 cm/360 是否一致，“公式与核对”中可查看完整计算过程并调整显示精度。
- **游戏库**
  - 内置 yaw 数据库（10 个常见游戏），来源以符号加文字标注（✓ 已验证、≈ 社区验证、? 待实测、★ 实测）；可搜索、筛选、添加和删除自定义预设，或一键设为换算的源/目标。
- **帧对齐发送**
  - F6 不再一次性发完整段 counts，而是按游戏帧率拆成固定小帧：默认 60 fps、每帧固定 16 counts、约 17 ms 一帧。
  - 最后不足 16 counts 的零头单独作为小尾帧发完，不会在末帧一次性释放；发完还会等待输入缓冲区排空、视角静止后再结束计时。
  - 发送线程使用最高优先级、QPC 绝对节拍和忙等，不走 `Thread.Sleep`，尽量避开系统调度抖动。
  - 可在“设置 → 鼠标与输入 → 发送节拍”中选择 30 / 60 / 90 / 120 / 144 / 165 / 240 fps；标定前建议关闭后台高负载程序，至少记录 3 个样本取平均。详见[发送节拍](#发送节拍帧对齐)。
- **游戏内悬浮窗（HUD）**
  - 置顶小窗，显示当前 count、有效 yaw、cm/360、步长、状态和按键提示；位置可在设置中选择屏幕四角。
  - 主窗口失去焦点时自动显示，切回工具时自动隐藏；`F3` 手动开关。
  - 无边框、鼠标穿透、不抢焦点；建议游戏使用“无边框窗口/窗口化全屏”，独占全屏可能盖住悬浮窗。
- **纯本地、免安装**
  - 自包含程序文件夹，整个文件夹复制即用；不写注册表、不装服务、不联网。
  - 设置、样本、自定义预设默认写到 `%LocalAppData%\YawLab`；exe 同目录放 `portable.txt` 时改为便携模式（`YawLabData` 子目录）。与 v1.x 的数据文件互相兼容。

![换算页](screenshots/convert.png)

![游戏库页](screenshots/library.png)

![设置页](screenshots/settings.png)

![游戏内悬浮窗](screenshots/hud.png)

> 截图由 CI 用 `tools/screenshot.ps1` 自动生成（简体中文、深色主题）；每次构建的产物 `YawLab-screenshot` 中还有英文和浅色主题版本。

## 运行要求

- Windows 10 / 11 x64。
- 发布包是自包含程序文件夹，不需要安装 .NET 运行时；整个 `YawLab` 文件夹一起复制，不要只拿 exe。
- 不需要管理员权限、不需要联网。
- 建议使用**无边框窗口 / 窗口化全屏**模式运行游戏，方便切回工具按热键，也能让悬浮窗可靠置顶。
- 建议在 Windows 鼠标设置里**关闭“提高指针精确度”**（鼠标加速）。标定页会检测并提示。

## 直接运行

1. 从 [Releases](https://github.com/LovelyOkay/YawLab/releases/latest) 下载并解压 `YawLab-<版本>-win-x64.zip`。
2. 双击 `YawLab.exe`。
3. 想便携保存数据，就在 exe 同目录放一个空文件 `portable.txt`（压缩包已带）。否则数据写到 `%LocalAppData%\YawLab`。
4. 首次运行 Windows 可能弹 SmartScreen；这是未签名 exe 的正常提示。确认来源后选择“更多信息 → 仍要运行”，或自行用源码构建。

## 训练场标定步骤（推荐流程）

1. **进训练场，找固定地标**：一面墙的垂直线、柱子边缘、靶子中心都可以。准星先停在起点，人物不要移动。
2. **关闭鼠标加速**，记下当前 DPI；在游戏里把腰射灵敏度先设为 `1.00`（若游戏允许）。这样 `yaw = 360 ÷ count` 可以直接读。标定期间关闭浏览器、录屏、下载、杀毒扫描等后台高负载程序，避免发送线程被抢占。
3. 在 YawLab 的“标定”页完成第 1 步“准备”，确认环境检查没有警告，然后按 `F6` 让软件发送一圈；**手离开鼠标**，只盯准星。
4. 准星没回到起点：按 `F7` 增加；转过头：按 `F8` 减少。每按一次都会自动再转一圈，观察新结果。方向反转后步长会自动减半，继续逼近。
5. 准星精确回正后，点“已回到参照点，记录样本”进入第 3 步（也可按 `F6` 再复核）。
6. 重复试转并至少记录 3 个样本；看“平均 yaw / 平均 cm/360 / σ count”和稳定度提示。σ 越小越稳定。
7. 想检查累积误差，在第 1 步“方向与步长”中设置验证圈数后按 `F9`；如果多圈后偏得明显，说明单圈 count 还不准，继续微调。
8. 在第 4 步“保存与换算”中给预设起名（例如 `我的游戏 · 腰射`），保存后可在换算页和游戏库中直接选用。

> 若游戏不允许把腰射灵敏度设为 1.00：把第 1 步的“游戏内腰射灵敏度”填成当前值，工具用 `yaw = 360 ÷ (count × 测量灵敏度)` 计算；cm/360 仍为 `2.54 × count ÷ DPI`（因为 count 本身就是在该灵敏度下测到的）。

更细的收敛示例、误差来源和 ADS 处理见 [docs/CALIBRATION.md](docs/CALIBRATION.md)。

## 发送节拍（帧对齐）

这是 2.2 版本对 F6 的核心改动。旧版把一整圈 counts 一次性交给 `SendInput`：游戏输入缓冲区会先积压，前几帧看起来匀速，末帧却把剩余位移集中结算，于是出现“尾段突然加速”。如果发送线程再被系统随机抢占，还会表现为偶发卡顿。

现在的 F6 不再“一次发完”，而是按游戏帧率一帧一帧送：

1. 按设置页选择的游戏帧率，计算每帧间隔（60 fps → 约 17 ms）。
2. 每个完整帧固定发送 **16 counts**；只有最后不足 16 counts 的零头，才作为单独的小尾帧发完。
3. 每帧都用 QPC 绝对时间累加节拍，不用 `Thread.Sleep`，也不主动让出线程；发送线程固定为最高优先级。
4. 最后一帧发完后，等待输入缓冲区排空、视角静止，再结束计时和记录落点。等待时间取 `max(160 ms, 3 × 帧间隔)`。
5. 发送期间如果按取消/关闭，会在当前帧结束后安全退出，不会留下半帧。

### 帧率怎么选

| 设置页帧率 | 帧间隔 | 每秒发送量（16 counts/帧） | 适用情况 |
|---|---:|---:|---|
| 30 fps | 约 33 ms | 约 480 counts/s | 游戏帧率低，或想更稳 |
| 60 fps | 约 17 ms | 约 960 counts/s | 默认，大多数训练场 |
| 90 fps | 约 11 ms | 约 1440 counts/s | 游戏稳定 90+ |
| 120 fps | 约 8 ms | 约 1920 counts/s | 游戏稳定 120+ |
| 144 fps | 约 7 ms | 约 2304 counts/s | 游戏稳定 144+ |
| 165 fps | 约 6 ms | 约 2640 counts/s | 游戏稳定 165+ |
| 240 fps | 约 4 ms | 约 3840 counts/s | 仅在游戏真的稳定 240+ 时 |

> 关键原则：**设置值不要高于游戏实际帧率**。帧率设得越高，单位时间塞给游戏的 counts 越多，越容易重新积压。出现尾段加速或偶发停顿时，先往低调一档（例如 60 → 30），不要往高调。

### 速度变慢是正常的

为了保证“每帧固定 16 counts、不积压”，F6 转完 5143 counts 现在约需 5.5–6 秒，比旧版慢。这是有意的：慢一点换稳定，尾段加速才会消失。不要在标定过程中追求“转得快”。

### 怎么判断改动生效

- 设置页显示 `60 fps · 每帧固定 16 counts · 帧间隔约 17 ms`。
- 按 F6 时，进度文字会先显示“发送完成 · 等待视角静止…”，约 0.2 秒后才显示最终用时。
- 把帧率调低（例如 30 fps）再试转，尾段突然加速应明显减轻或消失；如果仍然存在，说明瓶颈在游戏/渲染本身，而不是发送节拍。
- 最终 yaw 仍只由 count 决定；发送节拍只影响“转得匀不匀”，不改变 `yaw = 360 ÷ count` 的计算。

### 仍然偶发卡顿怎么办

发送线程已经用最高优先级和忙等尽量避开系统抢占，但**无法消除**游戏自身掉帧、GPU 帧生成、后台杀毒扫描等外部停顿。建议：

1. 标定前关闭浏览器、录屏、下载、杀毒扫描等后台高负载程序（界面已提示）。
2. 帧率选低一档，不要高于游戏实际帧率。
3. 至少记录 3 个样本取平均；偶尔一次卡顿不应该直接决定最终 count。
4. 如果游戏是独占全屏，改成无边框窗口，避免切回工具时游戏被挂起。

### 手动兜底（F4）

适合试转模式被游戏/反作弊拦截，或你只想先估一个初始值：

1. 按 `F4` 开始录制（界面显示“录制中”）。
2. 切回游戏，用鼠标慢慢转一整圈，回到起点。
3. 再按 `F4` 停止；工具显示录到的 counts。
4. 点“设为初始值”，再按 `F6` 进入正常的试转微调。

手动模式会同时使用 Raw Input 和全局低级鼠标钩子（WH_MOUSE_LL）作为兜底；后者是屏幕位移估算。部分游戏锁定/隐藏光标时，钩子可能读不到完整位移，此时以试转模式为准。

### 游戏内悬浮窗（F3）

进入训练场后，主窗口失去焦点时，会在设置的屏幕角落（默认右上角）自动出现一个置顶小窗：

- 大字显示**当前 count**，下面是 `有效 yaw` 和 `cm/360`；
- 底部显示轮次、步长、方向、样本数；
- 常驻显示 `F6 试转 · F7 增加 · F8 减少 · F9 验证`；
- 状态会显示“无初始值 / 正在试转 / 等待确认 / 正在录制 / 已收敛”。

悬浮窗是 `Topmost + WS_EX_NOACTIVATE + WS_EX_TRANSPARENT`：不抢游戏焦点、不挡鼠标点击。按 `F3`（或在 `Ctrl+K` 搜索中执行“显示/隐藏悬浮窗”）可手动开关；切回工具时它会自动隐藏，避免挡住主界面。

> 如果游戏是**独占全屏**，Windows 的普通置顶窗口可能被盖住；请改成无边框窗口/窗口化全屏。悬浮窗不读取游戏画面，也不注入游戏。

## 公式

界面上的公式与这里完全一致，可直接手算核对。

### 1. yaw

```text
yaw = 360 ÷ (count × 测量灵敏度)
```

测量灵敏度填 `1.00` 时：

```text
yaw = 360 ÷ count
```

例如 `count = 5143`：

```text
yaw = 360 ÷ 5143 = 0.069998 °/count
```

### 2. cm/360

```text
cm/360 = 2.54 × 360 ÷ (yaw × 游戏灵敏度 × DPI)
```

把 `yaw = 360 ÷ (count × 测量灵敏度)` 代入，且游戏灵敏度 = 测量灵敏度时：

```text
cm/360 = 2.54 × count ÷ DPI
```

例如 `count = 5143, DPI = 800`：

```text
cm/360 = 2.54 × 5143 ÷ 800 = 16.33 cm
```

> 这里的“游戏灵敏度”就是测量时游戏里的腰射灵敏度；cm/360 表示鼠标在桌面上移动多少厘米，游戏内准星转 360°。

### 3. 灵敏度换算

```text
目标灵敏度 = 源灵敏度 × (源 yaw × 源 DPI) ÷ (目标 yaw × 目标 DPI)
```

推导：让两边的 cm/360 相等，即

```text
2.54 × 360 ÷ (源 yaw × 源灵敏度 × 源 DPI)
=
2.54 × 360 ÷ (目标 yaw × 目标灵敏度 × 目标 DPI)
```

约掉常数后解出目标灵敏度，就是上面的公式。

例：VALORANT 0.07 @ 0.4 / 800 DPI → CS2 0.022 / 800 DPI：

```text
目标 = 0.4 × (0.07 × 800) ÷ (0.022 × 800) = 1.272727…
```

取 3 位显示为 `1.273`；两边的 cm/360 都是 `40.82 cm`。

### 4. 开镜（ADS）

工具用“有效 ADS yaw”做同样的换算：

```text
有效 ADS yaw = 腰射 yaw × ADS 倍率
```

如果你能单独测出该倍镜的 ADS yaw，用 `ADS 倍率 = ADS 有效 yaw ÷ 腰射 yaw` 换算出倍率再填入即可（界面不直接编辑 ADS yaw 覆盖值）。换算仍然套用第 3 条公式。

**注意**：ADS 倍率不是所有游戏都等于一个简单线性系数。CS2 的 `zoom_sensitivity_ratio`、Apex 的每个倍镜、COD 的 ADS 倍率都可能随 FOV/倍镜变化。内置表的倍率默认 `1.00` 只是占位，实际换算前请填游戏里真实的开镜倍率/灵敏度，并用训练场复核。

## 内置 yaw 数据库

| 游戏 | 腰射 yaw (°/count) | 标记 | 备注 |
|---|---:|---|---|
| VALORANT / 无畏契约 | 0.07 | 已验证 | 社区长期复现；Riot 未公开逐项 yaw 表 |
| CS2 | 0.022 | 已验证 | Source 2 |
| CS:GO | 0.022 | 已验证 | Source |
| Apex 英雄 | 0.022 | 已验证 | Source |
| 守望先锋 2 | 0.0066 | 已验证 | 社区长期验证 |
| 使命召唤：战区 / MW3 | 0.0066 | 已验证 | IW Engine |
| 命运 2 | 0.0066 | 已验证 | Tiger Engine |
| 堡垒之夜 | 0.005555 | 已验证 | Unreal 标准 yaw |
| 逃离塔科夫 | 0.125 | 社区验证 | 社区实测值，建议自行复核 |
| 三角洲行动 | 0.022 | **待实测** | 社区估计；另有 0.005555 说法，必须用本工具复核 |

数据库是**换算起点**，不是“绝对真理”。游戏版本、输入曲线、FOV 方案都可能变化；以你在当前版本训练场的实测结果为准。自定义预设会存在本地，不覆盖内置表。

> “已验证”表示**社区长期复现或引擎公开常量**，不是厂商逐项认证。每个值的置信度、依据和复核方法见 [docs/DATA_SOURCES.md](docs/DATA_SOURCES.md)。

## 快捷键

| 键 | 动作 |
|---|---|
| `F3` | 显示/隐藏游戏内悬浮窗 |
| `F6` | 试转一圈（当前 count） |
| `F7` | 增加：没回到起点时按 |
| `F8` | 减少：转过头时按 |
| `F9` | 连续验证多圈（“验证圈数”） |
| `F10` | 重置本轮（保留当前 count、步长回到 50，样本不清除） |
| `F4` | 手动录制开始 / 停止 |

热键是 `RegisterHotKey` 全局热键，游戏在前台也生效；如果某个键被其它软件占用，界面会提示冲突，按钮仍然可用。

## 从源码构建（可选）

项目是标准的 .NET 10 SDK 解决方案（`YawLab.slnx`），可以用 Visual Studio / Rider / VS Code 打开，也可以只用命令行。需要：

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)（版本由 `global.json` 约束）
- PowerShell 7（运行 `build.ps1`）

```powershell
.\build.ps1
```

产物输出到本地 `release\YawLab.exe`（框架依赖构建，本机需装 [.NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)，仅供开发调试；该目录被 .gitignore 排除，成品走 GitHub Releases，不进 Git）。

项目结构：

- `src/YawLab.Core`：纯计算与数据模型（`net10.0`，不依赖 Windows，可在 Linux/macOS 上测试）
- `src/YawLab.App`：WPF 界面与 Win32 服务（`net10.0-windows`）。界面 XAML 目前仍以嵌入资源形式在运行时加载
- `tests/YawLab.Core.Tests`：xUnit 单元测试
- `tests/InputSmoke`：SendInput → Raw Input 往返冒烟测试

设置、样本和自定义预设文件格式与 v1.x 完全兼容（包括 `\/Date(ms)\/` 日期格式），升级或回退都不会丢数据。

### 测试

```powershell
# 核心公式/状态/数据库/JSON 兼容性单元测试（也可以直接 dotnet test）
.\build.ps1 -Test

# SendInput -> Raw Input 往返测试（会短暂弹出一个隐藏测试窗口，需要可交互桌面）
.\build.ps1 -InputTest
```

`-InputTest` 会验证：注入 200 counts（固定 96 counts/帧，尾帧 8）后，Raw Input 接收端累计正好 200 counts。它不替代真实游戏测试。

### 打包免安装 zip

```powershell
.\build.ps1 -Package
```

产物：

```text
release\YawLab-<版本>-win-x64.zip   # 自包含程序文件夹，无需运行时
release\SHA256SUMS.txt
```

zip 内包含 exe、`portable.txt`、README、LICENSE、CHANGELOG、`docs/` 和 `screenshots/`；每次构建都会重新计算 SHA256。

### CI

- `.github/workflows/build.yml`：每次 push/PR 在 Linux 上跑单元测试，并在 `windows-latest` 上构建、测试、打包，上传 zip artifact。
- `.github/workflows/release.yml`：release-please 根据 Conventional Commits 自动维护发布 PR；合并后自动打标签、创建 GitHub Release，并在 Windows 上构建、测试、打包、上传 zip 和 SHA256SUMS。
- `.github/workflows/pr-title.yml`：检查 PR 标题是否为 Conventional Commits 格式且描述为中文。

`-InputTest` 需要可交互桌面，CI 里不运行；它保留给本地验证。

### 目录

```text
yawlab/
  src/YawLab.Core/     # 计算与数据模型（跨平台）
  src/YawLab.App/      # WPF 界面 + Win32 服务
  assets/              # games.json、图标、portable.txt 模板
  tests/               # xUnit 单元测试 + SendInput 往返冒烟测试
  docs/                # 标定细节、数据来源、发布说明
  .github/workflows/   # CI / release-please 自动发版 / PR 标题检查
  screenshots/         # 文档截图
  YawLab.slnx
  Directory.Build.props  # 版本号读取 version.txt
  version.txt          # 唯一版本来源（release-please 维护）
  build.ps1
  LICENSE
```

## 数据目录与卸载

- 默认：`%LocalAppData%\YawLab\`
  - `settings.json`
  - `samples.json`
  - `custom-games.json`
  - `error.log`（仅在异常时写）
- 便携模式：exe 同目录 `portable.txt` 存在时，使用 `exe\YawLabData\`。
- 卸载：删除 exe 和数据目录即可；没有注册表项、服务或驱动。

## 故障排查

| 现象 | 处理 |
|---|---|
| 按 F6 没反应 | 游戏必须在**前台**；工具在前台时会等待你切回游戏，超时会提示。确认热键未被占用。 |
| 游戏里完全不转 | 部分游戏忽略 `SendInput`；确认使用无边框/窗口模式，尝试以管理员身份运行工具（某些游戏以管理员启动时 UIPI 会拦截输入）。 |
| 转得太多/太少 | 先按 `F10` 重置本轮；差距很大就按 `F4` 重录一圈作为新起点；方向反了按 `F8`。 |
| 准星每次差一点 | 正常。用 F7/F8 把步长降到 1，多次记录取平均；`F9` 连转检查累积误差。 |
| 鼠标加速警告 | Windows 设置 → 鼠标 → 其它鼠标选项 → 指针选项 → 取消“提高指针精确度”。 |
| 手动录制没数字 | 先试转；若试转可用而录制不可用，换用窗口模式游戏或手动输入初始 count。钩子对锁定光标的游戏可能读不到位移。 |
| 游戏里看不到悬浮窗 | 先按 `F3` 确认悬浮窗已开启；游戏改无边框/窗口化全屏；独占全屏会盖住普通置顶窗口。 |
| 热键冲突 | 关闭占用 F3–F10 的软件；按钮操作不依赖热键。 |
| 杀软/SmartScreen 拦截 | 未签名 exe 的常见误报；可自行构建，或加入信任。工具不联网、不加载驱动。 |
| 数据写不进去 | 把 exe 放到可写目录，或删除只读的 `portable.txt` 改用 `%LocalAppData%`。 |

## 已知限制

- 只测 **yaw（水平）**，不测 pitch；绝大多数 FPS 的腰射水平/垂直灵敏度一致，但并非所有游戏都如此。
- 需要人能判断“准星是否精确回正”；视觉误差是主要误差源。
- 不同 FOV 下 360° 需要的 count 不变（360° 是完整一圈），因此 yaw 本身不受 FOV 影响；但开镜的 yaw/倍率可能随 FOV 变化。
- 部分游戏对合成输入、原始输入或灵敏度曲线有特殊处理；必须在目标游戏当前版本实测。
- ADS 倍率默认 1.00 仅为占位；不填真实倍率会得到错误的开镜结果。
- 没有在真实对局/反作弊环境中验证；请只在训练场使用。

## 参考

- KovaaK's SensitivityMatcher（思路参考）：<https://github.com/KovaaK/SensitivityMatcher>
- Sensswap 灵敏度换算社区：<https://sensswap.com>
- Mouse Sensitivity 社区换算器：<https://www.mouse-sensitivity.com/>
- 每个内置值的置信度和复核方法：[docs/DATA_SOURCES.md](docs/DATA_SOURCES.md)
- 三角洲行动等标记“待实测”的条目请以本工具结果为准。

## English summary

YawLab is a portable Windows x64 tool for measuring a game's hip-fire yaw with synthetic relative mouse counts, then converting sensitivity between games. It does not read game memory, inject processes or modify game files. Use it only in a training range. See [Releases](https://github.com/LovelyOkay/YawLab/releases/latest) for the ready-to-run zip, and [docs/CALIBRATION.md](docs/CALIBRATION.md) for the measurement procedure.

## License

[MIT](LICENSE) © 2026 LovelyOkay. 内置 yaw 数值和第三方链接仅作社区参考，不代表游戏厂商授权或认证。

## 版本

版本号遵循 [语义化版本 2.0.0](https://semver.org/lang/zh-CN/)，由 release-please 根据提交信息自动计算，唯一来源是 [`version.txt`](version.txt)。发版只走自动化流程，不手动打标签。变更记录见 [CHANGELOG.md](CHANGELOG.md)，贡献规范见 [AGENTS.md](AGENTS.md)。
