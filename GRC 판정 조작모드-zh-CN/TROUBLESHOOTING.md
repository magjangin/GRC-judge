[한국어](../GRC%20판정%20조작모드/TROUBLESHOOTING.md) · [English](../GRC%20판정%20조작모드-en/TROUBLESHOOTING.md) · [日本語](../GRC%20판정%20조작모드-ja/TROUBLESHOOTING.md) · [简体中文](../GRC%20판정%20조작모드-zh-CN/TROUBLESHOOTING.md)

> 本文档为韩语原版的翻译。

# GRC Judge Mod - 故障排查与调试指南

本文档汇总了**常见问题、原因分析与解决方法**，提供完整的故障排查参考。

## 1) 初始化相关问题

### 1.1 “模组未加载”

**现象**：MelonLoader 控制台中未显示 GRC Judge 模组

**原因分析**：

| 原因 | 检查方法 |
|------|----------|
| DLL 路径错误 | 检查是否放置在 `MelonLoader/Mods/`（或 `Mods/`）文件夹中 |
| DLL 名称错误 | 确认文件名是否与 `GRC judge.dll` 完全一致 |
| .NET 版本不匹配 | 核对游戏的 .NET 版本与模组目标框架版本 |
| 缺少 `MelonInfo` | 检查 `AssemblyInfo.cs` 中是否声明 `[MelonGame]` 和 `[MelonInfo]` |
| 编译错误 | 检查最近构建后 DLL 是否已更新 |

**解决方法**：

```csharp
// 1. 检查 AssemblyInfo.cs
[assembly: MelonInfo(typeof(GRCJudgeMod), "GRC Judge Mod", "1.0.0", "Author")]
[assembly: MelonGame("INTI CREATES", "GUNVOLT RECORDS Cychronicle")]

// 2. 检查 DLL 位置: <GameFolder>\Mods\GRC judge.dll

// 3. 重启 MelonLoader
```

### 1.2 “找不到 `Assembly-CSharp`”

**现象**：日志中出现 `"assembly not found"` 或 `"type not found"`

**原因**：
- 游戏仍在加载场景
- IL2CPP 游戏（无常规托管 `Assembly-CSharp`）
- 游戏版本更新

**解决方法**：

```csharp
// 当前代码
private static IEnumerator WaitForAssembly()
{
    int timeout = 0;
    while (!IsAssemblyLoaded("Assembly-CSharp") && timeout < 1000)
    {
        timeout++;
        yield return null;
    }
    
    if (timeout >= 1000)
    {
        MelonLogger.Error("Assembly-CSharp 加载超时！");
        yield break;
    }
    
    MelonLogger.Msg("Assembly-CSharp 已加载");
    // 继续打补丁
}

// 检测是否为 IL2CPP 游戏
private static bool IsIL2CPPGame()
{
    return AppDomain.CurrentDomain.GetAssemblies()
        .All(a => a.GetName().Name != "Assembly-CSharp");
}
```

## 2) Hook 相关问题

### 2.1 “找不到 `onJudgeMent` 方法”

**现象**：Harmony 补丁失败，判定修改不生效

**原因分析**：

```text
[原因检查清单]
□ 类型重命名: IntiCreates.cNotecWorkBase → 其他名称
□ 方法重命名: onJudgeMent → 其他名称
□ 方法移除: 游戏内部重构
□ 方法迁移: 移动到其他类
□ 编译优化: 方法被内联
□ 方法重载: 存在多个同名方法
```

**调试流程**：

```csharp
public static void DebugFindTargetMethod()
{
    var assembly = AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
    
    if (assembly == null)
    {
        MelonLogger.Error("未找到 Assembly-CSharp");
        return;
    }
    
    // 第 1 步: 查找 IntiCreates 命名空间中的所有类型
    var intiCreatesTypes = assembly.GetTypes()
        .Where(t => t.FullName?.StartsWith("IntiCreates") ?? false)
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] 共发现 {intiCreatesTypes.Count} 个 IntiCreates 类型:");
    foreach (var type in intiCreatesTypes)
        MelonLogger.Msg($"  - {type.FullName}");
    
    // 第 2 步: 在各类型中查找包含 "Judge" 的方法
    var judgeTypes = intiCreatesTypes
        .Where(t => t.GetMethods().Any(m => m.Name.Contains("Judge")))
        .ToList();
    
    MelonLogger.Msg($"[DEBUG] 包含 Judge 方法的类型:");
    foreach (var type in judgeTypes)
    {
        var methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name.Contains("Judge"))
            .ToList();
        
        MelonLogger.Msg($"  - {type.Name}:");
        foreach (var method in methods)
            MelonLogger.Msg($"    └─ {method.Name}");
    }
}

// 用法: 在 OnInitializeMelon 中调用
DebugFindTargetMethod();
```

**解决方法**：

```csharp
// 方法 1: 灵活名称搜索
private static MethodInfo FindJudgeMethod(Type type)
{
    var methods = type.GetMethods(
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
    );
    
    // 优先尝试精确匹配
    var exact = methods.FirstOrDefault(m => m.Name == "onJudgeMent");
    if (exact != null) return exact;
    
    // 部分匹配
    var partial = methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase) &&
        m.Name.Contains("Ment", StringComparison.OrdinalIgnoreCase)
    );
    if (partial != null) return partial;
    
    // 最后尝试: 包含 Judge 的任意方法
    return methods.FirstOrDefault(m => 
        m.Name.Contains("Judge", StringComparison.OrdinalIgnoreCase)
    );
}

// 方法 2: 依次尝试多种可能名称
private static void ApplyPatchWithFallback(Type type, Harmony harmony)
{
    var methodNames = new[] 
    { 
        "onJudgeMent",      // v1.0
        "OnJudgeMent",      // 其他命名风格
        "OnJudge",          // 简写版本
        "JudgeNote",        // 词序调换
        "Judge"             // 最终保底
    };
    
    MethodInfo targetMethod = null;
    foreach (var methodName in methodNames)
    {
        targetMethod = type.GetMethod(methodName, 
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        
        if (targetMethod != null)
        {
            MelonLogger.Msg($"[SUCCESS] 发现 {methodName} 方法！");
            break;
        }
    }
    
    if (targetMethod == null)
    {
        MelonLogger.Error("无法找到 Judge 方法");
        return;
    }
    
    // 执行补丁
    harmony.Patch(targetMethod, ...);
}
```

### 2.2 “Prefix/Postfix 未被调用”

**现象**：找到了方法，但 Hook 没有生效

**原因**：

```csharp
// ❌ 错误的方法签名
[HarmonyPrefix]
public static void OnJudgeMentPrefix()  // 缺少参数！
{
    // ...
}

// ✅ 正确的签名 (兼容 Harmony)
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, object[] __args)
{
    // ...
}

// 或指定具体参数类型
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object __instance, OnJudgeParam onJudgeParam)
{
    // ...
}
```

**验证方法**：

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    MelonLogger.Msg("[SUCCESS] Prefix 已调用！");  // 是否出现该日志？
    
    if (__args == null || __args.Length == 0)
    {
        MelonLogger.Warning("无参数");
        return;
    }
    
    MelonLogger.Msg($"参数个数: {__args.Length}");
    for (var i = 0; i < __args.Length; i++)
        MelonLogger.Msg($"  [{i}] {__args[i]?.GetType().Name ?? "null"}");
}
```

## 3) 判定修改相关问题

### 3.1 “修改了但判定没有变化”

**现象**：设置强制 Perfect 后游戏中仍然显示其他判定

**原因分析**：

```text
[原因检查清单]
□ Prefix 中未能找到目标字段
□ Enum 匹配失败 (注入了错误的值)
□ 字段为只读 (readonly)
□ Postfix 或游戏逻辑又把值覆盖了
□ 游戏优先采用了另一个判定来源
```

**调试步骤**：

```csharp
[HarmonyPrefix]
public static void OnJudgeMentPrefix(object[] __args)
{
    var onJudgeParam = FindOnJudgeParam(__args);
    if (onJudgeParam == null)
    {
        MelonLogger.Error("[DEBUG] 未找到 OnJudgeParam");
        return;
    }
    
    var paramType = onJudgeParam.GetType();
    MelonLogger.Msg($"[DEBUG] OnJudgeParam 类型: {paramType.FullName}");
    
    // 第 1 步: 列出所有字段
    var fields = paramType.GetFields(BindingFlags.Public | BindingFlags.NonPublic);
    MelonLogger.Msg($"[DEBUG] 字段数量: {fields.Length}");
    foreach (var field in fields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name} ({field.FieldType.Name}): {value}");
    }
    
    // 第 2 步: 查找判定相关字段
    var judgeFields = fields.Where(f => 
        f.Name.ToLower().Contains("judge") || 
        f.Name.ToLower().Contains("grade") ||
        f.Name.ToLower().Contains("type")
    ).ToList();
    
    MelonLogger.Msg($"[DEBUG] 判定相关字段:");
    foreach (var field in judgeFields)
    {
        var value = field.GetValue(onJudgeParam);
        MelonLogger.Msg($"  - {field.Name}: {value} ({field.FieldType.Name})");
        
        // 第 3 步: 尝试修改字段值
        if (field.FieldType.IsEnum)
        {
            try
            {
                var enumValues = Enum.GetValues(field.FieldType);
                var firstValue = enumValues.GetValue(0);
                field.SetValue(onJudgeParam, firstValue);
                
                var newValue = field.GetValue(onJudgeParam);
                MelonLogger.Msg($"  ✓ 修改后: {newValue}");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"  ✗ 修改失败: {ex.Message}");
            }
        }
    }
}
```

### 3.2 “Enum 值匹配失败”

**现象**：找到了字段，但无法设置枚举值

**原因**：

```csharp
// 游戏内部 Enum 数值与预期不一致
// 游戏: enum Judge { Perfect=10, Great=20, Good=30, Miss=40 }
// 模组: enum JudgeGrade { Perfect=0, Great=1, Good=2, Miss=3 }

// ❌ 仅靠名称直接解析可能无法应对变体
var targetValue = Enum.Parse(gameEnumType, "Perfect");
```

**解决方法**：

```csharp
public static object FindMatchingEnumValue(Type enumType, JudgeGrade target)
{
    var targetName = target.ToString();
    var names = Enum.GetNames(enumType);
    
    MelonLogger.Msg($"[DEBUG] Enum 类型: {enumType.FullName}");
    MelonLogger.Msg($"[DEBUG] 目标: {targetName}, 可选名称: {string.Join(", ", names)}");
    
    // 策略 1: 精确匹配
    var exactMatch = names.FirstOrDefault(n => 
        n.Equals(targetName, StringComparison.OrdinalIgnoreCase));
    
    if (exactMatch != null)
    {
        var value = Enum.Parse(enumType, exactMatch);
        MelonLogger.Msg($"[DEBUG] 精确匹配: {exactMatch} = {value}");
        return value;
    }
    
    // 策略 2: 部分匹配
    var partialMatches = names.Where(n => 
        n.Contains(targetName, StringComparison.OrdinalIgnoreCase)
    ).ToList();
    
    if (partialMatches.Count == 1)
    {
        var value = Enum.Parse(enumType, partialMatches[0]);
        MelonLogger.Msg($"[DEBUG] 部分匹配: {partialMatches[0]} = {value}");
        return value;
    }
    
    // 策略 3: 按位置索引匹配 (Perfect=第 1 项, Great=第 2 项, ...)
    var targetIndex = (int)target;
    if (targetIndex < names.Length)
    {
        var value = Enum.Parse(enumType, names[targetIndex]);
        MelonLogger.Msg($"[DEBUG] 位置匹配: {names[targetIndex]} (index {targetIndex}) = {value}");
        return value;
    }
    
    MelonLogger.Error($"[DEBUG] 未找到匹配的 Enum 值！");
    return null;
}
```

## 4) 统计相关问题

### 4.1 “统计未累计”

**现象**：`GetStatistics().GetTotalCount()` = `0`

**原因**：

```text
□ Postfix 未被调用 (→ 参见 2.2)
□ 因 IsNumJudgment() 全部被跳过
□ 统计累计逻辑有误
□ 误调用了统计重置
```

**排查代码**：

```csharp
[HarmonyPostfix]
public static void OnJudgeMentPostfix(object onJudgeParam)
{
    MelonLogger.Msg("[DEBUG] Postfix 调用 - 正在添加统计...");
    
    if (IsNumJudgment(onJudgeParam))
    {
        MelonLogger.Msg("[DEBUG] NUM 判定 - 跳过");
        return;
    }
    
    try
    {
        var result = ExtractJudgeResult(onJudgeParam);
        if (result == null)
        {
            MelonLogger.Warning("[DEBUG] JudgeResult 为 null");
            return;
        }
        
        GRCJudgeMod.GetStatistics().AddJudge(result);
        
        var stats = GRCJudgeMod.GetStatistics();
        MelonLogger.Msg($"[DEBUG] 已添加统计 - 总计 {stats.GetTotalCount()} 条");
    }
    catch (Exception ex)
    {
        MelonLogger.Error($"[DEBUG] 添加统计失败: {ex.Message}\n{ex.StackTrace}");
    }
}
```

### 4.2 “统计计算出错”

**现象**：`GetAccuracy()` 返回 `NaN` 或无穷大

**解决方法**：

```csharp
public double GetAccuracy()
{
    int total = GetTotalCount();
    
    // ❌ 风险: 除以零
    // return (perfectCount + greatCount) / (double)total * 100;
    
    // ✅ 安全
    if (total == 0)
        return 0.0;
    
    return (perfectCount + greatCount) / (double)total * 100;
}
```

## 5) 性能问题

### 5.1 “出现掉帧”

**现象**：游戏 FPS 骤降 (60 → 20)

**原因分析**：

```text
按优先级排序的原因:
1. 重复调用 Reflection (每次都获取 Assembly、Type、Field)
2. 日志输出过多 (每次判定都打日志)
3. 字符串操作 (每次都调用 ToLower())
4. GC 压力增大 (过度分配对象)
```

**解决方法** → 请参阅 [PERFORMANCE_OPTIMIZATION.md](PERFORMANCE_OPTIMIZATION.md)

### 5.2 “内存泄漏”

**现象**：游戏游玩时间越长内存占用越高

**调试方法**：

```csharp
private static class MemoryMonitor
{
    private static long lastMemory = 0;
    private static int callCount = 0;
    
    [HarmonyPostfix]
    public static void OnJudgeMentPostfix(object onJudgeParam)
    {
        callCount++;
        
        // 每 1,000 次调用检查一次内存
        if (callCount % 1000 == 0)
        {
            var currentMemory = GC.GetTotalMemory(false);
            var delta = currentMemory - lastMemory;
            
            MelonLogger.Msg($"[MEMORY] {currentMemory / 1024 / 1024}MB " +
                $"(+{delta / 1024}KB since last check)");
            
            lastMemory = currentMemory;
        }
    }
}
```

**常见原因与解决方法**：

| 原因 | 解决方法 |
|------|----------|
| 缓存无限增长 | 限制缓存大小并定期清理 |
| 事件监听器未取消订阅 | 在 `OnUnload()` 中清理 |
| 字符串持续累计 | 限制 `logBuffer` 大小 |
| 对象循环引用 | 使用弱引用 (`WeakReference`) |

## 6) 游戏版本兼容性

### 6.1 “游戏版本更新后模组失效”

**应对策略**：

```csharp
// 第 1 步: 检测游戏版本
private static string DetectGameVersion()
{
    return UnityEngine.Application.version;  // "1.2.3"
}

// 第 2 步: 拆分按版本划分的配置
private static Dictionary<string, GameConfig> versionConfigs = new()
{
    ["1.0"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.cNotecWorkBase",
        TargetMethod = "onJudgeMent",
        JudgeFieldName = "judgeType"
    },
    ["1.1"] = new GameConfig 
    { 
        TargetTypeName = "IntiCreates.Note.JudgeHandler",
        TargetMethod = "OnJudge",
        JudgeFieldName = "grade"
    }
};

// 第 3 步: 按版本加载配置
public static GameConfig GetConfig()
{
    var version = DetectGameVersion();
    var majorVersion = version.Substring(0, version.LastIndexOf('.'));
    
    if (versionConfigs.TryGetValue(majorVersion, out var config))
        return config;
    
    MelonLogger.Warning($"未知版本: {version}");
    return versionConfigs.Values.Last();  // 回退到最新配置
}
```

## 7) 日志分析指南

### 7.1 正常日志特征

```text
[正常运行场景]

1. 模组初始化:
   ✓ GRC judge Mod v1.0.0 loaded
   ✓ Assembly-CSharp found
   ✓ Harmony patch applied successfully

2. 游戏游玩:
   ✓ Judge: Perfect (已确认)
   ✓ [STATS] 100 judges processed, accuracy: 95.5%

3. 模组卸载:
   ✓ GRC judge Mod unloading...
```

### 7.2 错误日志解析

| 错误信息 | 含义 | 解决方法 |
|----------|------|----------|
| `"Assembly-CSharp not found"` | 游戏场景尚未加载完成 | 等待或重启 |
| `"Type not found"` | 版本不匹配 | 检查游戏版本 |
| `"Method not found"` | 方法名已更改 | 手动查找并更新配置 |
| `"Field access failed"` | 权限不足 | 添加 `BindingFlags.NonPublic` |
| `"Enum parse error"` | 名称不匹配 | 检查枚举值并重新映射 |

---

**常规排查流程**：查看日志 → 定位原因 → 查阅 [ARCHITECTURE.md](ARCHITECTURE.md) → 修复 → 重新测试
