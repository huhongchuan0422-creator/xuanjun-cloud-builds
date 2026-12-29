# 安卓钱包原生控件核对

在 GitHub 托管的 Android 35 模拟器里使用无联网权限的隔离宿主和合成数据。通用端点击两类抵扣券并返回。企业端通过钱包原生“查看记录”进入同一张卡片所对应的账单。两张账单分别有两条和零条关联流水。每次返回都比较原列表的金额位置。没有登录、扣款、退款、发券或发布。

| 屏幕 | 通用抵扣券 | 通用新人券 | 企业钱包 | 企业 FW1042 | 企业 FW1041 |
| --- | --- | --- | --- | --- | --- |
| 390 dp · 160 dpi | [列表](../52467889836/general/money-390-1-list.png) → [百元券](../52467889836/general/money-390-1-hundred.png) → [返回](../52467889836/general/money-390-1-hundred-back.png) | [新人券](../52467889836/general/money-390-1-newcomer.png) → [返回](../52467889836/general/money-390-1-newcomer-back.png) | [钱包](../52467204272/enterprise/money-390-1-wallet.png) · [抵扣券](../52467204272/enterprise/money-390-1-allowance.png) | [订单](../52467204272/enterprise/money-390-1-orders.png) → [有流水](../52467204272/enterprise/money-390-1-bill-1.png) → [返回](../52467204272/enterprise/money-390-1-bill-1-back.png) | [无流水](../52467204272/enterprise/money-390-1-bill-2.png) → [返回](../52467204272/enterprise/money-390-1-bill-2-back.png) |
| 320 dp · 160 dpi | [列表](../52467889836/general/money-320-1-list.png) → [百元券](../52467889836/general/money-320-1-hundred.png) → [返回](../52467889836/general/money-320-1-hundred-back.png) | [新人券](../52467889836/general/money-320-1-newcomer.png) → [返回](../52467889836/general/money-320-1-newcomer-back.png) | [钱包](../52467204272/enterprise/money-320-1-wallet.png) · [抵扣券](../52467204272/enterprise/money-320-1-allowance.png) | [订单](../52467204272/enterprise/money-320-1-orders.png) → [有流水](../52467204272/enterprise/money-320-1-bill-1.png) → [返回](../52467204272/enterprise/money-320-1-bill-1-back.png) | [无流水](../52467204272/enterprise/money-320-1-bill-2.png) → [返回](../52467204272/enterprise/money-320-1-bill-2-back.png) |
| 390 dp · 480 dpi | [列表](../52467889836/general/money-390-3-list.png) → [百元券](../52467889836/general/money-390-3-hundred.png) → [返回](../52467889836/general/money-390-3-hundred-back.png) | [新人券](../52467889836/general/money-390-3-newcomer.png) → [返回](../52467889836/general/money-390-3-newcomer-back.png) | [钱包](../52467204272/enterprise/money-390-3-wallet.png) · [抵扣券](../52467204272/enterprise/money-390-3-allowance.png) | [订单](../52467204272/enterprise/money-390-3-orders.png) → [有流水](../52467204272/enterprise/money-390-3-bill-1.png) → [返回](../52467204272/enterprise/money-390-3-bill-1-back.png) | [无流水](../52467204272/enterprise/money-390-3-bill-2.png) → [返回](../52467204272/enterprise/money-390-3-bill-2-back.png) |

## 字距和证据边界

390 dp 的百元券详情中，可用面额的文字右边界由 [221](../52467204272/general/money-390-1-hundred.png) 调到 [228](../52467889836/general/money-390-1-hundred.png)。三倍密度下由 [221.33](../52467204272/general/money-390-3-hundred.png) 调到 [228](../52467889836/general/money-390-3-hundred.png)。边界采用不含终点的矩形，按密度折算。原金额、点击区、标签、计数和业务规则保持不变。模拟器系统字体、日期提示和原设备不同。通用券列表及企业明细的部分金额仍需同版实机核对。

- [通用修正前](../52467204272/general/index.json) · [通用修正后](../52467889836/general/index.json) · [企业明细](../52467204272/enterprise/index.json)
- [双端原生控件运行](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52467204272) · [通用字距复核](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52467889836) · [云端归档](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52468416766)

仅记录可公开的原生控件和界面状态。实际交付版本的安装、授权与独立验收仍需单独核对。
