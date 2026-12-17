# v0.1 阶段 1–4 验证矩阵

## v0.115.0 隔离实机复测

玩家已在普通商店和黑市目视确认，还款按钮不会遮住卡牌价格。

在不连接 Steam 的独立游戏副本中，用愚者测试了普通商店的足额购买、卡牌和药水贷款、超额拒绝、欠款凭证的移除保护、部分及全额还款。持有欠款时测试了卡牌序列化往返，清债后测试了玩家序列化往返。

实测发现旧商店场景路径已被游戏移除。改用 `NStandardMerchantRoom.AssetPaths` 后，黑市场景、商品编号、7 张牌／3 件遗物／3 瓶药水、库存开关和先古遗物的金币及最大生命扣除通过。会员卡折扣、折扣后贷款、补货遗物补牌及离开黑市后再进普通商店也通过。复制器的替换结算验证了遗物总数与金币不变。

本次测试通过游戏方法驱动，未覆盖真实手柄／鼠标操作、完整磁盘存读档、复制器选页以及双人联机状态同步。

状态词：`自动测试通过` 表示已有可重复测试；`游戏内确认` 表示已由当前测试版本实际操作；
`待专项验证` 表示代码已存在，但尚未单独完成该场景的运行验证。

| 用例 | 覆盖位置 | 当前状态 |
|---|---|---|
| 借 1 金币 | `LoanMathTests.BorrowOneGoldUsesExactShortfall` | 自动测试通过 |
| 恰好借到 MaxDebt | `BorrowExactlyToMaxDebtIsAllowed` | 自动测试通过 |
| 尝试超过 MaxDebt | `BorrowBeyondMaxDebtIsRejected` | 自动测试通过 |
| 多次融资仍只有一张 Debt Curse | `DebtManager.TryAddDebtAsync` 的查找/复用/去重 | 核心贷款流程游戏内确认；重复卡专项验证待补 |
| 部分还款 | `LoanMath` 边界测试 + `DebtManager.TryRepayAsync` | 自动测试通过；游戏内确认 |
| 全额还款 | `TryRepayAsync` 的零值内部移除路径 | 自动测试通过；移除卡牌待专项确认 |
| 活跃债务存档/读档 | `SavedSpireField` + `Player.FromSerializable` 补丁 | 待专项验证 |
| 清债后存档/读档 | 零债务卡清理 | 待专项验证 |
| 普通卡牌移除不能删除 Debt Curse | 三层移除保护补丁 | 待专项验证 |
| 内部清债可以删除 Debt Curse | `DebtRemovalAuthorization` | 待专项验证 |
| 原版足额购买不受影响 | 无融资预约时原任务原样返回 | 游戏内确认 |
| 失败购买不改变金币/债务/库存 | 失败分支恢复金币、不提交债务；库存依赖原版失败契约 | 自动逻辑覆盖；运行期故障待验证 |
| 贷款购买药水 | 通用 `MerchantEntry.OnTryPurchaseWrapper` 融资预约 | 游戏内确认 |
| 贷款移除卡牌 | `MerchantCardRemovalEntry.OnTryPurchaseWrapper` 专用补丁 | 游戏内确认 |
| 取消贷款移除卡牌 | 专用补丁失败分支释放预约并恢复金币 | 游戏内确认 |
| 还款入口属于商店布局 | 挂载为 `%MerchantCardRemoval` 同级节点并跟随库存动画 | 游戏内确认；最新无延迟修复待目视回归 |
| 手柄进入与退出还款操作 | 卡牌移除槽右侧进入；滑杆上方或确认按钮左侧返回 | 静态检查；实机手柄未验证 |
| 手柄选择精确金额 | `HSlider` 步长 1，左右调节，上下切换确认 | 已实现；实机手柄未验证 |
| 无债务时点击还款 | 原版商人气泡显示自定义本地化对白 | 游戏内确认 |
| 有债务但无金币时点击还款 | 原版商人气泡显示自定义本地化对白 | 游戏内确认 |
| 普通购买后刷新可还金额 | `NMerchantInventory.OnPurchaseCompleted` 后刷新 | 游戏内确认 |
| 16 种语言键与占位符一致 | `LocalizationCoverageTests` | 自动测试通过 |
| 欠款凭证第二行不显示字面 `NL` | `EveryDebtCardPlacesAutomaticRemovalOnANewLine` | 自动测试通过；游戏内目视待确认 |
| 可牺牲与可复制规则相互独立 | `RelicDuplicatorPolicyTests.SacrificeAndDuplicateUseSeparateLifecycleChecks` | 自动测试通过 |
| Starter 必须通过多实例安全检查 | `StarterRequiresExplicitMultiInstanceApprovalToDuplicate` | 自动测试通过 |
| Ancient/故事/任务/宠物/全局状态默认拒绝 | `UnsafeRelicsAreRejectedByBothOperations` + 游戏模型适配层 | 自动规则测试通过；待游戏内抽查 |
| 未知 Mod 遗物默认拒绝 | `UnknownModRelicsAreRejectedByDefault` | 自动测试通过 |
| 复制器不使用金币或贷款 | `VanillaIsolationTests.RelicDuplicatorDoesNotUseGoldOrLoans` | 自动测试通过 |
| 成功后遗物总数不变 | `RelicDuplicatorService` 前后数量断言与回滚 | 静态检查通过；待游戏内确认 |
| 每次事件只成功一次 | 成功后立即 `SetEventFinished`，服务按玩家加锁并重新校验实例 | 静态检查通过；待游戏内确认 |
| 复制器鼠标/键盘/手柄与多人选择 | 原版 `RelicSelectCmd.FromChooseARelicScreen` | API 检查通过；待游戏内确认 |
| 大量遗物不会超出选择画面 | `RelicSelectionPaginationTests`，每页最多 8 件 | 自动测试通过；待游戏内目视确认 |
| 复制器启用开关与概率 | `ConfiguredEventSelection` + BaseLib 配置滑杆 | 自动测试通过；待自然生成确认 |

当前自动化测试共 75 项并全部通过。债务、商店及黑市已有的实机结果以 `PROJECT_STATUS.md` 为准；
下一轮应优先完成遗物复制器的普通遗物、Starter、取消、重复确认、存档及双人同步验证。
