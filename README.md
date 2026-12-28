# DesktopMeter · 桌面监控

Windows 桌面上的网速和硬件监控小窗。每秒查看上传、下载和本次累计流量，双击即可收成单行网速条。使用 C# 和 WPF 编写，支持托盘、置顶和背景透明度调节。

以下两张预览使用演示数据。

![完整面板，显示实时网速、最近一分钟的曲线和硬件状态](docs/panel.png)

![网速条，绿色向下箭头代表下载，紫色向上箭头代表上传](docs/strip.png)

## 快速开始

从 [最新发行版](https://github.com/huangkai840-arch/DesktopMeter/releases/latest) 下载 Windows x64 程序 **DesktopMeter.exe** 并双击运行，或按下方步骤自行构建。首次启动时，面板会置顶显示在主屏右下角。无需安装，退出时单击右上角的 ×。升级前请在系统托盘退出旧版本。

## v1.2.0 · 主板与传感器

右键面板或网速条，选择 **主板与传感器**。也可点击小窗后按 **Ctrl + S**。这里显示主板型号、匹配结果和每一项温度、转速的来源。打开此页会展开网速条，恢复硬件采样。

![传感器来源面板，型号与读数均为演示数据](docs/sensors.png)

**先试自动识别。** 对已有合适驱动或固件接口的电脑，程序会尝试读取原厂数据。无需为普通网速、内存、CPU 使用率或刷新率启动传感器软件。

**华硕、微星、技嘉、华擎等主板** 可通过下列任意一种本机数据源接入。具体项目由主板、BIOS、驱动和数据源实际报告的内容决定。同一芯片组下不同主板的风扇接口可能不同。

1. [HWiNFO](https://www.hwinfo.com/download/) 用户可在传感器模式下启用 **Shared Memory Support**（共享内存支持），保持传感器窗口运行。DesktopMeter 只读共享内存。数据源停止发布后，过期读数会失效。
2. [Libre Hardware Monitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases) 用户可在 **Options → Remote Web Server** 中将监听地址限制到本机 **127.0.0.1**、端口设为 **8085** 并启动服务。无需开放局域网端口。DesktopMeter 仅在发现 LibreHardwareMonitor 进程时尝试读取本机 /data.json，不跟随重定向或发送凭据。若当前配置要求登录，可改用共享内存。旧版 Libre Hardware Monitor 和 Open Hardware Monitor 也可通过本机 WMI 提供读数。

等几秒后再次查看 **主板与传感器**。若只有 Fan 0、Fan 1、System Fan 等未注明部件的名称，先对照厂商软件或主板手册，点击面板中的 **CPU 风扇** 或 **GPU 风扇** 选择正确的读数。温度也可单独选择。已指定的来源离线时显示「—」，重连后恢复。点 **自动识别** 可清除该项绑定。列表只显示对应类型的有效数据，不把转速百分比作为 RPM。

自动匹配优先保留原厂读数。对于外部传感器，程序识别 Intel CPU Package、AMD Core (Tctl/Tdie)、GPU Core 等名称，跳过显存结温、显卡热点等不同测点。双显卡机器可逐项指定温度与风扇。手动绑定不改变 GPU 使用率的来源。

## 将监控窗口放在副屏

在 Windows 显示设置中选择「扩展这些显示器」。右键单击面板或网速条，在「显示位置」下选 **优先副屏**。也可以让小窗获得焦点后按 **Ctrl + 2**，按 **Ctrl + 1** 回主屏。托盘图标的右键菜单也提供这两个操作。

![只有主屏时，右键菜单会保留副屏偏好并显示等待连接](docs/screens.png)

选中后，小窗移到目标屏幕工作区的右下角，避开任务栏。可以拖动微调位置。屏幕断开时会临时回到主屏，原来的屏幕偏好会保留。重新接入后，完整面板和网速条会按当前模式返回目标屏幕。仅移动监控窗口，不修改 Windows 的主屏、分辨率或显示模式。面板中的刷新率始终表示主屏刷新率。

有多块副屏时，「优先副屏」选择编号最小的非主屏。也可以在菜单中按编号选取指定显示器。编号对应 Windows 当前的 DISPLAY 编号，换接口或重新排列后可能发生变化。

### 命令行接口

在程序所在目录运行以下任一命令。若已启动，将指令交给运行中的窗口，不会再打开一个小窗。使用其他文件名时请替换命令中的 DesktopMeter.exe。

~~~powershell
.\DesktopMeter.exe --screen secondary
.\DesktopMeter.exe --screen primary
.\DesktopMeter.exe --screen 3
~~~

第一条优先使用副屏，第二条回到主屏，第三条指定 DISPLAY3。没有目标屏幕时先使用主屏。直接启动不带参数时沿用已保存的选项。

## 兼容性

| 功能 | 运行条件 |
| --- | --- |
| 桌面窗口、网速条 | Windows x64、.NET Framework 4.8。已在 Windows 11 x64 实测 |
| 下载、上传和流量统计 | Windows 可读取收发字节数的 Wi-Fi 或以太网网卡 |
| 内存、CPU 使用率、主屏刷新率 | Windows 系统接口。刷新率按主屏显示模式读取，游戏 FPS 不在其中 |
| NVIDIA 显卡 | NVML 温度、负载、显存。驱动与显卡支持时也读取第一只风扇的 RPM |
| 机械革命 GM7MG7M | 原厂控制台 ACPI 驱动提供 CPU 温度与双风扇，显卡温度也可作为备用读数 |
| 联想部分 Legion / 拯救者 | 固件需提供 LENOVO_GAMEZONE_DATA 温度或 LENOVO_FAN_METHOD 转速。仅带编号的风扇需手动匹配 |
| 惠普、戴尔部分机型 | HP Instrumented BIOS 或 Dell DCIM 的 WMI 数值传感器。可能需要电脑已有的对应管理组件和权限 |
| ASUS / MSI / GIGABYTE / ASRock 等台式机主板，其他笔记本 | 通过 HWiNFO、Libre Hardware Monitor 或兼容 WMI 接口获取温度及风扇读数 |
| Intel / AMD 处理器，AMD Radeon / Intel Arc 等显卡 | 通过上述本机数据源读取可用温度、转速与 GPU 核心负载。显存读数仍需 NVML |

**验证范围**　实机为 Windows 11、机械革命 GM7MG7M 和 RTX 3070 Laptop。其他品牌已用模拟输入检查解析、传感器匹配和断开行为，未逐款进行实体硬件验证。请以传感器来源面板为准。未返回有效读数的项目显示「—」。只有已验证的 GM7MG7M 会使用专用 EC 读数路径。

## 常用操作

| 需要做的事 | 怎么操作 |
| --- | --- |
| 移动小窗 | 按住标题或面板空白处拖动。新位置会自动保存 |
| 收成网速条 | 双击面板空白处，点击顶栏的收起图标，或按 Ctrl + M |
| 恢复完整面板 | 双击网速条或点击右侧向上的箭头 |
| 置顶或取消置顶 | 点击图钉或按 Ctrl + T |
| 回看网速 | 将鼠标移到下载或上传曲线上，底部会显示相应时刻的读数 |
| 切换单位和背景透明度 | 右键单击窗口或点击顶栏的「···」按钮 |
| 暂时隐藏 | 按 Ctrl + H，或在右键菜单中选择「隐藏到系统托盘」 |
| 找回窗口 | 单击系统托盘中的双箭头图标，或再次运行程序。若窗口在其他屏幕，右击托盘图标选择「移回主屏右下角」 |
| 完全退出 | 点右上角的 × 或右击系统托盘图标选「退出」 |

键盘快捷键在小窗获得焦点时生效。收成网速条或隐藏到托盘后，网速和流量统计继续，CPU、显卡及风扇采集会暂停。

## 读数说明

- 网速每秒更新一次，取活动 Wi-Fi 与有线网卡的收发字节差除以实际间隔，包含局域网传输。程序会过滤常见的虚拟网卡和回环接口。多网卡时显示合计。界面中的连接标记表示网卡处于活动状态。
- 上传和下载表示电脑当前产生的流量。程序不主动下载文件测速，也无法根据空闲时的网速推断宽带上限。字节模式每 1024 进一级，比特模式每 1000 进一级，每字节换算 8 比特。
- 两张曲线独立缩放，显示最多最近 60 秒的变化。首次启动、断网、切换网卡、系统唤醒或计数器重置时，缺少可比较的间隔会显示「—」。连续两次采样均无流量时显示零。
- 本次累计统计从程序启动起可核对的字节增量，退出后清零。不会储存网速历史、收发内容、访问记录或账户信息。
- 完整面板每两秒更新硬件数据。CPU 和 GPU 两行依次给出使用率、温度和风扇每分钟转数。底部显示内存与显存使用率和 Windows 主屏设置的刷新率。将鼠标停在相应位置可查看更多信息。

## 本地数据

程序不安装驱动，不修改风扇、电源或网络设置，也不添加自启动。手动传感器绑定仅保存本地标识摘要，不记录读数历史。屏幕偏好、位置、窗口模式、置顶、单位、背景不透明度和绑定配置保存在 `%LOCALAPPDATA%\DesktopMeter\layout.ini`。关闭程序后删除这个文件即可重置偏好。

## 从源码构建

在 Windows x64 上解压源码包，在该目录打开 PowerShell。构建脚本调用本机 .NET Framework 4.8 的 C# 编译器和 WPF 库，无需下载外部软件包。

~~~powershell
.\Build.ps1
~~~

生成的 DesktopMeter.exe 可单独使用。图标已嵌入程序。需要运行测试时，在可写目录中执行以下命令。

~~~powershell
.\Build.ps1 -Test
.\Tests.exe 15
.\Tests.exe live
.\Tests.exe screens
.\Tests.exe sensors
~~~

第一项测试覆盖计数器、单位切换与历史记录边界，采集 15 帧并保存实机预览及边界状态截图。第二项测试以隐藏窗口验证展开、收起、隐藏、恢复和关闭流程。第三项测试读取实际屏幕列表，检查菜单和跨进程切屏，并用模拟布局验证多屏定位、拔插和坐标边界。第四项测试用模拟输入、独立共享内存和临时本机 HTTP 服务验证传感器识别、断开、绑定和面板交互。测试设置文件放在当前目录，与日常使用的设置分开。

## 技术参考

可查阅 [Libre Hardware Monitor 的本机 JSON 服务](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/master/LibreHardwareMonitor.Windows.Forms/Utilities/HttpServer.cs)、[HWiNFO 共享内存说明](https://www.hwinfo.com/forum/threads/shared-memory-support.18/)、[联想 Gamezone 接口](https://docs.kernel.org/wmi/devices/lenovo-wmi-gamezone.html) 和 [HP WMI 传感器单位](https://github.com/torvalds/linux/blob/master/drivers/hwmon/hp-wmi-sensors.c)。第三方传感器软件需单独运行并遵守各自许可。

显卡状态通过 [NVIDIA NVML 设备查询](https://docs.nvidia.com/deploy/nvml-api/latest/api/group__nvmlDeviceQueries.html) 读取。主板传感器的适配参考了 [ecwatch 的 Windows 驱动读取接口](https://github.com/monaican/ecwatch/blob/main/main_windows.go) 和 [Uniwill 传感器定义](https://github.com/Wer-Wolf/uniwill-laptop/blob/master/uniwill-acpi.c)。本仓库不包含厂商驱动或第三方二进制库。

