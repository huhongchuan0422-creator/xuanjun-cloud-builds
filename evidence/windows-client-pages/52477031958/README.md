# 找回密码及紧急求助

本次用原生 WPF 控件核对两个提示和求助表单，所有输入均为合成样本。未触发登录、发送验证码、修改密码或提交工单。找回页包含完整标题、输入区与两个按钮，紧急求助使用独立容器，不能作为客户实装页面签收。

| 场景 | 原生记录 |
| --- | --- |
| 提示与输入对齐 | [邮箱](recovery-address.png) · [验证码](recovery-code.png) |
| 1140×761 求助页 | [初始](help-1140-top.png) · [拉高输入框与错误提示](help-1140-bottom.png) |
| 806×525 求助页 | [初始](help-806-top.png) · [拉高后滚底](help-806-bottom.png) |

[图像摘要](index.json) · [取图和控件检查](../../../jobs/windows-client-pages/RecoveryView.cs) · [云端作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52477031958)
