# 恶意不息（No Rest for the Wicked）职业测试版 — 联机共享拾取 MOD

> 专为《恶意不息》**职业测试版（Playtest / Class System Beta）** 适配的联机共享拾取 MOD（MelonLoader）。  
> 解决多人联机时“资源只有一份、先到先得”的痛点：**任意一名玩家拾取物品或金币，同国度内所有在线玩家都会自动获得一份完全相同的复制品！**

---

## 核心功能

- **全员共享拾取**：任意玩家拾取地面资源/材料、开启宝箱（`WorldChest`）、击杀怪物/Boss 掉落、任务/悬赏/挑战奖励、农作产物及金币时，同国度内其他在线玩家的背包都会自动获得一份复制品。
- **完整保留属性**：复制的装备与物品会保留原有的稀有度、词条、强化等级与准确的堆叠数量。
- **保留获得提示**：接收复制物品的玩家同样会收到游戏原生的物品/金币获得提示。
- **满包防吞保护**：当接收方背包已满时，会自动尝试存入该玩家的**房屋储物箱**；如果箱子也满了，会在其脚下生成掉落袋，避免物品丢失。
- **防刷/防重复机制**：
  - 自动跳过玩家主动丢在地上再捡起的袋子（防止通过丢弃反复刷物品）。
  - 自动跳过商店购买、玩家交易、强化附魔、符文提取、从玩家私人箱子拿取等来源。
  - 自动跳过游戏本身已经全员分发的任务关键道具（`DistributeWhenLooted`）。

---

## 适用版本

- **游戏版本**：《恶意不息》职业测试版（Playtest，Unity `6000.3.30f1` / `ItemRef` 新物品架构）
- **前置框架**：MelonLoader `v0.7.4` Open-Beta / Nightly 或更高兼容版本（.NET 6 / IL2CPP）

> 注：社区原有的旧版 `SharedChestLoot` 在职业测试版会因为底层重构（`ItemRef` 及 `Il2Cpp.PlayerMenu` 变动）直接报错崩溃；本 MOD 已针对职业测试版的最新底层接口重新编写。

---

## 安装教程（新手向）

### 1. 安装前置框架 MelonLoader
1. 前往 MelonLoader 官方发布页下载适配《恶意不息》职业测试版的版本（推荐 `v0.7.4` Open-Beta / Nightly）：  
   https://github.com/LavaGang/MelonLoader/releases
2. 将 MelonLoader 安装到游戏根目录（例如：`...\SteamLibrary\steamapps\common\NoRestForTheWicked\`）。
3. 先启动一次游戏，等待 MelonLoader 自动生成 `Mods`、`UserData` 等文件夹后关闭游戏。

### 2. 安装本 MOD
1. 下载本仓库中的 **`WickedSharedLoot.dll`**（点开文件后点击“下载”，或在右侧 **发行版 / Releases** 页面下载）。
2. 将 `WickedSharedLoot.dll` 复制到游戏根目录下的 **`Mods`** 文件夹内：
   ```text
   NoRestForTheWicked/
   └── Mods/
       └── WickedSharedLoot.dll
   ```
   > 如果你之前装过旧版报错的 `SharedChestLoot.dll`，请务必将其删除或移出 `Mods` 文件夹。
3. 启动游戏。看到 MelonLoader 控制台出现以下日志即代表加载成功：
   ```text
   Hook OK: InventoryAPI.NotifyItemAdded
   Hook OK: InventoryAPI.AddGold
   Hook OK: InventoryAPI.TransferContainerLootToHero
   Hook OK: CommandProcessingSystem.ExecuteTransferAllContainerLootItemsPlayerCommand
   Hook OK: CommandProcessingSystem.ExecuteTransferContainerLootItemPlayerCommand
   WickedSharedLoot v1.0.0 ready (5/5 hooks active).
   ```

---

## 联机必读（非常重要）

1. **所有联机玩家必须全部安装**：  
   《恶意不息》联机底层采用 **Photon Quantum 确定性帧同步**，所有客户端必须运行完全一致的逻辑。**你和你的朋友必须都安装同一份 `WickedSharedLoot.dll`，且保持配置一致**，否则联机时会出现不同步（Desync）或掉线。
2. **存档备份建议**：  
   测试版游戏更新频繁，使用任何 MOD 前都建议先备份本地存档，并仅在和熟人游玩的私人国度中使用。

---

## 自定义配置

首次运行游戏后，可在 `游戏目录/UserData/MelonPreferences.cfg` 中找到 `[WickedSharedLoot]` 配置项（**注意：修改带 `[ALL PLAYERS MUST MATCH]` 标记的配置后，所有联机玩家必须改成一样的值**）：

| 配置项 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `Enabled` | `true` | 总开关，启用/禁用本 MOD |
| `ShareItems` | `true` | 是否共享拾取到的物品 |
| `ShareGold` | `true` | 是否共享拾取到的金币 |
| `ShareSources` | `Loot, StaticPickup, ViewSidePickup, WorldChest, Quest, Challenge, Bounty, Event, Payload, Farming` | 允许触发共享的物品来源列表 |
| `SkipDroppedBags` | `true` | 忽略从玩家丢弃袋中拾取的物品（防刷物品） |
| `NotifyReceivers` | `true` | 接收复制物品的玩家是否弹出获得提示 |
| `OverflowToHouseChest` | `true` | 背包满时是否优先存入房屋储物箱 |
| `LogShares` | `true` | 在控制台记录每次共享日志（仅影响本地日志，不影响联机同步） |

---

## 从源码编译（开发者）

如果你需要自行修改代码或适配后续游戏更新：

1. 安装 [.NET 8 SDK](https://dotnet.microsoft.com/download)（或 .NET 6+ SDK）。
2. 确保你的游戏已通过 MelonLoader 启动过一次并生成了 `MelonLoader\Il2CppAssemblies\`。
3. 修改 `WickedSharedLoot.csproj` 中的 `<GameDir>` 为你的实际游戏路径。
4. 在项目目录执行编译命令：
   ```powershell
   dotnet build WickedSharedLoot.csproj -c Release
   ```
5. 编译产物位于 `bin/Release/net6.0/WickedSharedLoot.dll`。

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源，欢迎自由分享与二次适配。
