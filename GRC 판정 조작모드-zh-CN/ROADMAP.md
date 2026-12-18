[한국어](../GRC%20판정%20조작모드/ROADMAP.md) · [English](../GRC%20판정%20조작모드-en/ROADMAP.md) · [日本語](../GRC%20판정%20조작모드-ja/ROADMAP.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/ROADMAP.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 改进路线图与未来方向

本文档整理了**项目的开发路线图、技术债务与后续规划**。

## 1) 版本历史

### v1.0.0（当前）
- ✅ 基础判定 Hook
- ✅ 强制 Perfect
- ✅ 基础统计收集
- ✅ 基于 Harmony 的补丁
- ✅ 兼容 MelonLoader

**主要局限**：
- ❌ 无快捷键/UI
- ❌ 无法实时修改配置
- ❌ 日志过多
- ❌ 缓存不完善

---

## 2) v1.1.0（优先级：HIGH）

### 2.1 预计时间表
- **计划**：2026 年 1 月~2 月
- **目标**：性能与稳定性改进

### 2.2 核心功能

#### 2.2.1 强化 Reflection 缓存

```csharp
// Before: 每次判定都搜索 Assembly
var assembly = AppDomain.CurrentDomain.GetAssemblies()
    .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");

// After: 首次发现后缓存
private static Assembly cachedAssembly = null;

public static Assembly GetAssembly()
{
    return cachedAssembly ??= AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
}
```

**预期效果**：
- 每秒处理量：500 → 1,000+（2 倍）
- CPU 占用率：15% → 5%
- FPS 提升：50 → 55+

#### 2.2.2 统一日志策略

```csharp
// Before: 日志分散
MelonLogger.Msg("判定: " + grade);
DebugMod.Log("判定: " + grade);  // 在别处

// After: 统一接口
Logger.Log(LogLevel.Info, "判定: " + grade);
Logger.Log(LogLevel.Debug, "详细信息", debugmod: true);
```

#### 2.2.3 日志缓冲

```csharp
// 收集 1,000 次判定的日志后一次性写入
// 效果: 磁盘 I/O 减少 99%
```

### 2.3 缺陷修复

- [ ] 改进 `NUM` 判定排除逻辑
- [ ] 降低 Enum 匹配失败率
- [ ] 排查内存泄漏
- [ ] 强化异常处理

### 2.4 测试

```text
测试项:
□ 连续游玩 100 首曲目（检查内存泄漏）
□ 多种曲目（验证兼容性）
□ 测量掉帧情况
□ 验证统计准确率
```

---

## 3) v1.2.0（优先级：HIGH）

### 3.1 预计时间表
- **计划**：2026 年 2 月~3 月
- **目标**：功能扩展与 UI 改进

### 3.2 核心功能

#### 3.2.1 快捷键系统

```text
// 预计快捷键绑定
- Ctrl+J: 切换判定修改开关
- Ctrl+Shift+J: 切换模式 (Perfect/Great/Stats)
- Ctrl+Alt+J: 输出统计
- F2: 重置
```

**实现计划**：
```csharp
public class HotkeyManager
{
    [HarmonyPrefix]
    private static void OnKeyDown(KeyCode key)
    {
        if (Input.GetKeyDown(KeyCode.J) && Input.GetKey(KeyCode.LeftControl))
        {
            ToggleManipulation();
        }
    }
}
```

#### 3.2.2 简易 UI 浮层

```text
游戏画面右上角:
┌─────────────────────────┐
│ GRC Judge Mod v1.2      │
│ Mode: Perfect           │
│ Accuracy: 95.3%         │
│ Perfect: 100/105        │
└─────────────────────────┘
```

#### 3.2.3 按曲目保存统计

```csharp
// UserData/GRCJudgeMod/songs/ 文件夹
// - song_name_difficulty.json
// - 每首曲目的最高准确率、游玩次数、最后游玩时间
```

### 3.3 改进项

- [ ] 更精准的 Enum 匹配算法
- [ ] 支持控制台命令 (`setmode`、`stats`、`reset`)
- [ ] 自动检测游戏版本

---

## 4) v1.3.0（优先级：MEDIUM）

### 4.1 预计时间表
- **计划**：2026 年 3 月~4 月
- **目标**：新增高级功能

### 4.2 核心功能

#### 4.2.1 多判定模式

```csharp
public enum JudgeModePreset
{
    AllPerfect,      // 所有判定 → Perfect
    GradeBased,      // 保持真实判定
    TimingBased,     // 根据时机误差决定
    Hybrid,          // Perfect 50%, 真实判定 50%
    Custom           // 用户自定义
}
```

#### 4.2.2 判定分析仪表盘

```text
每周准确率趋势:
一 二 三 四 五 六 日
90 91 92 93 95 94 96 (%)

近期连续 Perfect:
███████░░░ 7/10

时机偏向:
提前 ████████░░ 80%
延迟 ██░░░░░░░░ 20%
```

#### 4.2.3 事件系统

```csharp
// 插件开发者可订阅事件
JudgeEvents.OnJudgeProcessed += MyHandler;
JudgeEvents.OnStatsUpdated += MyHandler;
```

### 4.4 规划中的附加功能

- [ ] 按游戏版本自动加载配置
- [ ] 基于 Web 的统计查看器（本地服务器）
- [ ] 自动保存截图
- [ ] 判定音效反馈（可选）

---

## 5) v2.0.0（优先级：LOW，长期规划）

### 5.1 预计时间表
- **计划**：2026 年下半年~2027 年
- **目标**：架构重构与通用化

### 5.2 核心变更

#### 5.2.1 与具体游戏解耦的架构

**当前**：
```text
GRC Judge Mod
  └─ 仅支持 GUNVOLT RECORDS Cychronicle
```

**目标**：
```text
GRC Judge Framework
  ├─ GUNVOLT RECORDS Cychronicle 插件
  ├─ (其他音乐游戏) 插件
  └─ (其他音乐游戏) 插件
```

#### 5.2.2 基于配置文件的适配

```json
// config/gunvolt.json
{
  "game": "GUNVOLT RECORDS Cychronicle",
  "version": "1.0~1.2",
  "targetType": "IntiCreates.cNotecWorkBase",
  "targetMethod": "onJudgeMent",
  "judgeGradeField": "judgeType",
  "enumValueMap": {
    "PERFECT": 0,
    "GREAT": 1
  }
}
```

#### 5.2.3 IL2CPP 支持

```csharp
// 当前: 基于 .NET Assembly
// 目标: 同时支持 IL2CPP 游戏
```

### 5.3 主要功能

- [ ] 多游戏支持
- [ ] 插件市场
- [ ] 在线统计同步（可选）
- [ ] 移动端应用联动（查看成绩）
- [ ] 基于社区的配置共享

---

## 6) 技术债务（Technical Debt）

### 6.1 急需解决（v1.1）

#### 6.1.1 硬编码的值

```csharp
// ❌ 当前 (硬编码)
private const string TARGET_TYPE = "IntiCreates.cNotecWorkBase";
private const string TARGET_METHOD = "onJudgeMent";

// ✅ 规划 (配置化)
private static string targetType;
private static string targetMethod;

// 从配置文件或配置 API 加载
```

#### 6.1.2 文档不足

```csharp
// ❌ 当前
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }

// ✅ 规划 (XML 文档)
/// <summary>启用/禁用判定修改。</summary>
/// <param name="enable">是否启用</param>
/// <param name="forcedGrade">强制等级 (null=禁用)</param>
public void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null) { }
```

### 6.2 长期改进（v1.3+）

#### 6.2.1 测试覆盖率不足
- 单元测试：0%
- 集成测试：10%
- **目标**：70% 以上

#### 6.2.2 性能优化不足
- 重复调用 Reflection
- 冗余日志
- GC 压力较高

#### 6.2.3 错误处理改进
- 部分异常未处理
- 失败时缺乏回退机制

---

## 7) 社区反馈整合计划

### 7.1 反馈收集渠道

```text
1. GitHub Issues
   - 缺陷报告
   - 功能请求
   
2. Discord 服务器
   - 实时讨论
   - 社区投票
   
3. 问卷调查
   - 季度用户满意度
   - 确定优先级
```

### 7.2 优先级决策流程

```text
1. 收集 Issue (1 个月)
2. 社区投票 (1 周)
3. 开发者评审 (1 周)
4. 纳入路线图 (官方公告)
5. 开始开发
```

---

## 8) 资源需求

### 8.1 开发人力

```text
现状: 1 人 (个人项目)
需求:
- 核心开发者: 1 人 (全职)
- 测试人员: 1 人 (兼职)
- 文档编写: 1 人 (兼职)
- UI/UX 设计师: 0.5 人 (可选)
```

### 8.2 测试环境

```text
需求:
- GUNVOLT RECORDS Cychronicle 游戏
- 多种 PC 配置 (笔记本、台式机)
- 多种操作系统 (Windows 10、11)
```

---

## 9) 成功指标（KPI）

### 9.1 v1.1.0 目标

| 指标 | 当前 | 目标 |
|------|------|------|
| FPS 影响 | -15% | -5% |
| 日志体积/小时 | 1MB/小时 | 0.1MB/小时 |
| 缺陷报告 | - | <5 条/月 |

### 9.2 v1.2.0 目标

| 指标 | 目标 |
|------|------|
| 下载量 | 500+ |
| GitHub Star | 20+ |
| 活跃用户 | 100+ |
| 社区满意度 | 4.5/5.0 |

### 9.3 v1.3.0 目标

| 指标 | 目标 |
|------|------|
| 下载量 | 2,000+ |
| 插件数量 | 5+ |
| 支持语言 | 5+ |
| 可维护性评分 | 90+ |

---

## 10) 迁移指南

### 10.1 v1.0 → v1.1

```text
兼容性: 100% 保持
无需迁移
(推荐自动升级)
```

### 10.2 v1.1 → v1.2

```text
兼容性: 99% (需手动配置快捷键绑定)
迁移步骤:
- 备份配置文件
- 重新配置 MelonPreferences.cfg
```

### 10.3 v1.2 → v2.0

```text
兼容性: 70% (存在重大变更)
迁移步骤:
- 插件结构变更
- 命名空间变更
- 部分 API 移除/新增
```

---

## 11) 成果衡量与汇报

### 11.1 月度进展报告

```text
每月 1 日发布:
- 已完成功能
- 进行中的工作
- 已知问题
- 下月计划
```

### 11.2 版本发布公告

```text
时间表:
v1.1.0: 2026 年 2 月 15 日 (预计)
v1.2.0: 2026 年 3 月 15 日 (预计)
v1.3.0: 2026 年 4 月 15 日 (预计)
v2.0.0: 2027 年 1 月 (预计)

每个版本包含:
- 变更日志 (Change Log)
- 升级指南
- 新功能教程
```

---

## 12) 常见问题解答

### Q1：是否会与在线模式冲突？

**A**：当前为本地模式，因此无法在线游玩。计划在 v2.0 中改进。

### Q2：是否计划支持其他游戏？

**A**：计划在 v2.0 中支持多游戏，并将调整为插件架构。

### Q3：是否有开源计划？

**A**：目前未公开。正在考虑在 v1.3 之后开源到 GitHub。

### Q4：是否有移动端版本计划？

**A**：已纳入长期规划，但优先级较低。

### Q5：维护会持续到什么时候？

**A**：至少保证持续至 2027 年。欢迎社区贡献者参与。

---

**本路线图可能会根据实际情况调整。**  
**最新信息请关注 GitHub Issues 或官方 Discord 服务器。**
