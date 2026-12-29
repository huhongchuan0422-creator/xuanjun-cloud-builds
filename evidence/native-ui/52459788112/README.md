# 原生 Android 界面取证

[云端原作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52459788112)用 Android 35 断网模拟器运行两套原生界面源，原始提交为 454cc189d62021e9ffa192b9b1bf071d7eca34a8。未连接任何生产账号，未向用户发信、拨号、转账或录屏。临时签名仅供云端运行。

## 企业版

[完整索引](enterprise/index.json) · [三项领取条件](enterprise/gift-320-end.png) · [停止状态](enterprise/screen-assist-390-stop-settled.png) · [返回再打开](enterprise/screen-assist-390-again.png) · [勾选首帧](enterprise/meeting-invite-390-first.png) · [勾选稳定态](enterprise/meeting-invite-390-checked-true.png) · [取消](enterprise/meeting-invite-390-checked-false.png)

企业版离线宿主显示三种看屏预览状态，校验时每次点击前重新定位按钮。通话界面仅显示预览入口。没有测量真实控制效果或语音媒体。

## 通用版

[完整索引](general/index.json)保留 320 宽三个原始未完成标记。初次测量把 390 宽的最小文字高度用于所有画幅。按照 WorkspacePages.scale 和 dp 的实际规则，[复算作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52461262539)对 24 张原图验摘要，并核对原始边界、滚动、返回和切页状态。未重绘、替换或放宽同宽度的原始判断。

| 页面 | 宽 320 | 宽 390 |
| --- | --- | --- |
| 生态权益值 | [末项](general/benefits-320-after-scroll.png) | [末项](general/benefits-390-after-scroll.png) |
| 邀请好友 | [末项](general/invite-320-after-scroll.png) | [末项](general/invite-390-after-scroll.png) |
| 明细 | [末项](general/share-records-320-after-scroll.png) | [末项](general/share-records-390-after-scroll.png) |

320 宽的标签和末行分别为 16、21 像素，底部剩余 60 像素。390 宽对应 20、25 像素，底部剩余 73 像素。从设置返回恢复末项，切换共建共享页签回到顶部。六组复算均符合上述条件，每组四个反例均被拒绝。复算只解释这批截图的几何判定，不改变原作业状态。

[归档作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52460983050)按两件产物的包摘要及逐图 SHA-256 保留 67 张合成数据截图。客户安装包、真机和独立验收另计。
