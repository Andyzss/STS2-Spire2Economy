# 遗物复制器实机测试

## 快速进入

在一局游戏中打开调试控制台。先确保自己至少拥有两件可安全处理的遗物，然后输入：

```text
event SPIREECONOMY-RELIC_DUPLICATOR_EVENT
```

如果当前遗物不足，可先添加普通遗物：

```text
relic add MAW_BANK
relic add RED_MASK
```

## 必测流程

候选遗物超过 8 件时，确认选择画面只显示当前批次；返回事件页后可使用“上一批遗物”与
“下一批遗物”切换，所有候选应恰好出现一次且没有遗物位于画面外。

### 1. 普通复制

1. 记录进入事件前的遗物总数。
2. 选择 `Maw Bank` 作为消耗品。
3. 选择 `Red Mask` 作为复制目标并确认。
4. 确认 `Maw Bank` 消失、`Red Mask` 变成两件，遗物总数不变。
5. 确认事件进入完成状态，不能再次复制。

### 2. Starter 复制

1. 保留角色自带的 Starter 遗物，并准备一件可消耗的普通遗物。
2. 消耗普通遗物，选择 Starter 遗物作为复制目标。
3. 确认生成第二个独立实例，遗物总数不变；进入战斗检查效果是否各自触发。

当前明确通过多实例静态安全检查的 Starter：

- Black Blood / Burning Blood
- Cracked Core / Infused Core
- Divine Right / Divine Destiny
- Ring of the Snake / Ring of the Drake

Bound Phylactery 与 Phylactery Unbound 带有宠物语义，默认不会出现在选择列表中。

### 3. 默认拒绝项

依次添加以下遗物并重新进入事件，确认它们不会出现在可复制列表：

```text
relic add MEMBERSHIP_CARD
relic add THE_COURIER
relic add LORDS_PARASOL
```

Ancient、Event/剧情推进、Quest、宠物、可堆叠、拾取时立即生效以及未知 Mod 遗物也应默认被隐藏。

### 4. 取消与返回

- 在选择消耗品时取消：遗物不变。
- 在选择复制目标时取消：遗物不变。
- 在确认页返回：遗物不变。
- 直接离开事件：遗物不变。

### 5. 经济隔离

完成一次复制前后记录 Gold 与 Debt，二者都必须完全不变；事件不应触发贷款、还款或商店购买逻辑。

### 6. 自然出现概率

在“模组配置 → 高塔经济 → 遗物复制器”中验证：

- 关闭“启用遗物复制器事件”后不会自然出现；调试指令仍可用于测试。
- 概率设为 0% 时不会自然出现。
- 概率设为 100%、拥有安全组合且本局未访问时，下一个可替换的问号事件应进入遗物复制器。
