# 企业 Windows 邀请成员和 AI 昵称

在 Windows 托管环境加载原生 WPF 控件，输入均为合成值。表格展示客户区内的实际控件区域，邀请按 345 DIP 宽、昵称正文按 480 DIP 宽取图，昵称上方设置页签未包含在正文检查中。[原始读数与逐图 SHA-256](index.json)包括区域在宿主中的坐标。

| 状态 | 客户区 1140×806 | 客户区 806×525 |
| --- | --- | --- |
| 三位成员，未选 | [345×743](invite-1140-empty.png) | [345×462](invite-806-empty.png) |
| 选中一位 | [345×743](invite-1140-one.png) | [345×462](invite-806-one.png) |
| 选中两位 | [345×743](invite-1140-two.png) | [345×462](invite-806-two.png) |
| 取消选择 | [345×743](invite-1140-clear.png) | [345×462](invite-806-clear.png) |
| 外部邮箱新增行 | [345×743](invite-1140-external.png) | [345×462](invite-806-external.png) |
| 仅列出已加入的成员 | [345×743](invite-1140-joined.png) | [345×462](invite-806-joined.png) |
| 昵称为空，使用原字标 | [480×703](nickname-1140-default.png) | [480×430](nickname-806-default.png) |
| 40 字当前对话与群聊点名预览 | [480×703](nickname-1140-long.png) | [480×430](nickname-806-long.png) |
| 清空昵称，恢复字标 | [480×703](nickname-1140-return.png) | [480×430](nickname-806-return.png) |

- 成员姓名、昵称、掩码邮箱、空白区和圆圈命中同一复选框。读回每行选中状态及圆圈内蓝白像素。更换勾选成员后清除额外的历史可见授权。窄窗需要滚动才能看到邀请历史。
- 空白昵称禁用报价。40 字昵称显示在两行预览中，清空后恢复为默认字标。两种宽度均核对恢复后的图像摘要。
- 使用控件命中检查与原生 UI 自动化切换选择。未登录、发邀请、移除成员、询价、下单或付款。这里不能证明实际安装件或同版独测通过。
- [前次取图](../52474424873/)的邀请图片因子项位置偏移不能使用。本次先渲染 WPF 根节点，依控件实际位置提取，拒绝透明帧和状态重复的错误图。

[控件代码](../../../jobs/windows-client-pages/PeopleViews.cs) · [运行记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52474963528) · [归档记录](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52475108904)
