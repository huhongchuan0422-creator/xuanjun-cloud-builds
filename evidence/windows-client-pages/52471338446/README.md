# 企业桌面侧栏 · WPF 控件复核

[本次工作流](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52471338446) 在 Windows 托管运行器加载原侧栏样式、导航高亮、短窗间距和滚动恢复代码，逐帧读取原生窗口客户区和 WPF 根节点宽高。图只保存左栏。标题、价格和长列表使用合成样本，未加载整套企业客户端或登录真实工作区。

| 实测客户区 | 两个状态 | 同区域核对 |
| --- | --- | --- |
| 1140×806 | [新建聊天](rail-wide.png) · [还原后](rail-returned.png) | 两次图像摘要一致，首项上方 9 DIP |
| 1140×806 | [综合管理](rail-section-0.png) · [财务管理](rail-section-1.png) | 当前项底色 #DCEAFB、前景色 #0754B6 |
| 1140×806 | [采购管理](rail-section-2.png) · [销售管理](rail-section-3.png) | 选中左边线 2 DIP，切走后标题水平位置保持 |
| 1140×806 | [企业服务](rail-service.png) · [设置管理](rail-settings.png) | 核对父项、价格与单位的文字层级，设置在底部 |
| 1140×767 | [新建聊天](rail-compact.png) | 仅收紧现有间距。聊天历史下沿 655，固定区上沿 657.5 DIP |
| 806×525 | [初始](rail-short.png) · [滚到底](rail-short-end.png) | 初始只能看见部分知识产权查询。滚底后该项完整，聊天历史下沿 407.5，固定区上沿 415.5 DIP |
| 806×525 | [20 个项目与 20 条对话](rail-long-end.png) · [再次装入](rail-long-reopen.png) | 偏移均为 1696.5 DIP，图像摘要一致，第 20 条和底部设置可见 |

[逐张摘要](index.json) · [几何记录](measurements.json) · [原生方法](../../../clients/enterprise-windows/EnterpriseClient.cs) · [测试范围](../../../jobs/windows-client-pages/NavigationChecks.cs)

滚动和点击由隔离控件用例触发。含前一轮已通过的控件检查，不累加计算。首次宽窗实际只达到 1044×788，未作为同尺寸结论。后续核对仍需要实际客户安装版本、按正常路径操作的整窗和独立验收。
