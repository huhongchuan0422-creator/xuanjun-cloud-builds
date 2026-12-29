# 玄钧AI新 · 四端原生界面源码

此目录按本批确认的界面范围公开。保留原生 WPF 和 Android 控件、模板及交互代码。云端运行器使用本仓库的 jobs 目录执行隔离检查。

| 客户端 | 页面源 | 编译边界 |
| --- | --- | --- |
| 企业 Windows | [EnterpriseSettings](enterprise-windows/EnterpriseSettings.cs)、[EnterpriseClient](enterprise-windows/EnterpriseClient.cs)、[通话状态](enterprise-windows/EnterpriseNativeMeeting.cs) | 账号页背景和表单、员工表格、收银弹窗、会议状态等界面方法 |
| 通用 Windows | [聊天](general-windows/NativeChat.cs)、[导航](general-windows/ProjectNavigation.cs)、[数据图表](general-windows/Analytics.cs)、[宿主源](general-windows/host/) | host 目录供完整项目引用，依赖其余宿主，不与同名方法重复编入 |
| 企业 Android | [EnterprisePages](enterprise-android/EnterprisePages.java)、[邀请通话](enterprise-android/MeetingInvite.java)、[企业聊天](enterprise-android/EnterpriseChat.java)、[账号页](enterprise-android/EnterpriseAccountViews.java) | 展示模型只保留视图所需字段与金额输入格式检查 |
| 通用 Android | [WorkspacePages](general-android/WorkspacePages.java)、[页面状态](general-android/WorkspaceState.java)、[离线入口](general-android/ReviewActivity.java) | 页面与原生绘图，离线样本使用保留域名，未接调度服务 |

共享界面见 [Windows](windows-shared/) 与 [Android](android-shared/)。[来源清单](sources.json)记录原文件名、范围和本批源码 SHA-256。范围取原文件行号，闭区间，WPF 方法保留所需的 using 和 partial 类声明。通用桌面图表使用嵌套展示类型 Metrics.cs。宿主提供运行时数据。外部权限、账号、密钥、客户资料、生产账务、调度服务、安装件及签名均不在公开范围内。

[Windows 原生界面检查](../jobs/windows-native-ui/) · [Android 原生界面检查](../jobs/android-enterprise-ui/)

公开代码及其隔离检查不能证明任何正式安装版本已通过独立验收。未授予本仓库中第三方组件原许可范围之外的权利。

## 从源文件到界面检查

- [Windows 构建和验证脚本](../jobs/windows-client-pages/) 在 Windows 托管环境分开编译通用与企业界面。离线读取器只编译，公开版本将正式域名替换成保留域名。用例不需客户会话。
- [Android 构建和验证脚本](../jobs/android-client-pages/) 使用 Android 35、Java 8 目标、Android 原生控件、模拟器临时签名和离线样本。两款页面只在一次性模拟器中运行。清单不请求网络、麦克风或控制权限。企业测试宿主只解释页面跳转，不操作真实账户。通用版从 ReviewActivity 进入。
- [初始弹窗](../evidence/windows-native-ui/52455963508/first-gift-window.png)、[首笔未达标](../evidence/windows-native-ui/52455963508/unmet-gift-window.png)和[已达标](../evidence/windows-native-ui/52455963508/met-gift-window.png)来自云端独立 WPF 控件，未发券。对应[实测记录](../evidence/windows-native-ui/52455963508/index.json)可核对字节数与摘要。
- 两套字体分别沿用原产品资源，保留 [Bootstrap Icons 许可](general-android/LICENSE.icons.txt)。品牌图仅用于玄钧AI新的客户端展示。

[Windows 作业记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52457668284) · [Android 作业记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions?query=branch%3Acodex%2Fui-native-1229)

## 公开界面检查结果

| 内容 | 证据 | 覆盖范围 |
| --- | --- | --- |
| 企业和通用 Windows | [两套 WPF 代码编译及检查](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52457668284) | 企业 32 项、通用 6 项界面方法。安装后读取程序仅编译 |
| 企业 Windows 六类收银 | [36 张原生界面和控件位置](../evidence/windows-client-pages/52462408814/) · [运行记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52462408814) | 扩展检查共计企业 165 项、通用 6 项，已包含上一行。使用合成数据，未付款 |
| 企业 Windows 看屏和会议 | [原生绑定与判断代码](../jobs/windows-client-decisions/) · [72 项检查摘要](../evidence/windows-client-decisions/52464757282/index.json) · [运行记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52464757282) | 13 项指令选择、52 项指令及确认、7 项会议回调身份检查。界面绑定仅编译。未操作桌面、采集声音或接通会议 |
| 企业 Android | [原生模拟器图例](../evidence/native-ui/52459788112/enterprise/) | 63 帧已记录，保留 39 张供直接核对 |
| 通用 Android | [原生模拟器图例](../evidence/native-ui/52459788112/general/) | 48 帧已记录，保留 28 张。原有三个窄屏判定未通过，已按两种宽度的原始行高[复算](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52461262539) |

[Android 首次完整记录和复核范围](../evidence/native-ui/52459788112/)含原始失败、取证修正及验收边界。打开 [Windows 脚本](../jobs/windows-client-pages/) 或 [Android 脚本](../jobs/android-client-pages/) 可查看执行方法。

[安卓钱包、账单和两种抵扣券的同宽实图](../evidence/native-ui/wallet/)含两档屏幕宽度和两种显示密度，逐项列出详情和返回状态。

[企业窗口发送状态](../jobs/windows-client-decisions/ComposerChecks.cs)在独立 WPF 控件中检查返回窗口、输入框重新获得焦点、撤权、旧回调、超时及草稿保留。[首轮 44 项](../evidence/windows-client-decisions/52469067806/index.json)和[补充切窗后的 56 项](../evidence/windows-client-decisions/52469401923/index.json)有重合，按最后一轮计。测试使用离线响应，没有使用客户会话或发送聊天。

[企业桌面侧栏 13 张图](../evidence/windows-client-pages/52471338446/)包含四个管理页、服务、设置、两种高度、窄窗和长列表返回。每帧记录了实际客户区大小，仅核对原生控件。

[两端窗口尺寸读回](../evidence/windows-client-pages/52472815399/size-log-index.json)记录 11 次 WPF 测试窗口的目标尺寸、实际客户区和工作区限制，使用两端的原窗口尺寸方法。[云端结果](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52472815399)显示，只有 806×525、852×602 两种窗口完全位于本次工作区内。较大窗口只验证界面取图尺寸。此项未安装客户程序。

[企业桌面邀请成员和 AI 昵称](../evidence/windows-client-pages/52474963528/)含两档客户区下的 18 张实际控件图，覆盖成员多选、切换、取消和长昵称预览。均为隔离检查。

[企业桌面登录输入区](../evidence/windows-client-pages/52475962088/)展示空白、填写、禁用和恢复等六个状态。使用独立原生字段，未登录服务。

[找回密码与紧急求助](../evidence/windows-client-pages/52477031958/)覆盖原生输入区、返回入口和窄窗滚动，全部为隔离样本。
