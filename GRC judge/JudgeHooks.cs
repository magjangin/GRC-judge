using System;
using System.Collections.Concurrent;
using System.Reflection;
using MelonLoader;

namespace GRC_judge
{
    /// <summary>
    /// 판정 메서드 후킹 클래스
    /// </summary>
    public static partial class JudgeHooks
    {
        // 판정 조작 설정
        private static bool enableJudgeManipulation = false;
        private static JudgeGrade? forcedJudgeGrade = null;

        public static bool IsJudgeManipulationEnabled => enableJudgeManipulation && forcedJudgeGrade.HasValue;

        /// <summary>
        /// 판정 조작 활성화/비활성화
        /// </summary>
        public static void SetJudgeManipulation(bool enable, JudgeGrade? forcedGrade = null)
        {
            enableJudgeManipulation = enable;
            forcedJudgeGrade = forcedGrade;
            MelonLogger.Msg($"판정 조작: {(enable ? "활성화" : "비활성화")} {(forcedGrade.HasValue ? $"(강제: {forcedGrade.Value})" : "")}");
        }

        private static readonly ConcurrentDictionary<(Type, string), FieldInfo> FieldCache = new ConcurrentDictionary<(Type, string), FieldInfo>();
        private static readonly ConcurrentDictionary<(Type, string), PropertyInfo> PropertyCache = new ConcurrentDictionary<(Type, string), PropertyInfo>();
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> AllFieldsCache = new ConcurrentDictionary<Type, FieldInfo[]>();
        private static readonly ConcurrentDictionary<(Type, JudgeGrade, bool), object> EnumTargetCache = new ConcurrentDictionary<(Type, JudgeGrade, bool), object>();

        private static FieldInfo GetCachedField(Type type, string name) =>
            FieldCache.GetOrAdd((type, name), key => key.Item1.GetField(key.Item2, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

        private static PropertyInfo GetCachedProperty(Type type, string name) =>
            PropertyCache.GetOrAdd((type, name), key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

        private static FieldInfo[] GetCachedAllFields(Type type) =>
            AllFieldsCache.GetOrAdd(type, t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

        private static object GetCachedEnumTarget(Type enumType, JudgeGrade grade, bool allowPartial)
        {
            return EnumTargetCache.GetOrAdd((enumType, grade, allowPartial), key =>
            {
                Array enumValues = Enum.GetValues(key.Item1);
                string targetName = key.Item2.ToString().ToUpperInvariant();
                if (!key.Item3)
                {
                    foreach (var enumVal in enumValues)
                    {
                        if (enumVal.ToString().ToUpperInvariant() == targetName) return enumVal;
                    }
                    return null;
                }

                string[] possibleNames =
                {
                    targetName,
                    targetName + "_JUDGE",
                    "JUDGE_" + targetName,
                    targetName + "_TYPE",
                    "TYPE_" + targetName,
                    "E_" + targetName,
                    targetName + "_E",
                    "ENUM_" + targetName,
                    targetName + "_ENUM"
                };

                foreach (var enumVal in enumValues)
                {
                    string enumName = enumVal.ToString().ToUpperInvariant();
                    foreach (var possibleName in possibleNames)
                    {
                        if (enumName == possibleName || enumName.Contains(possibleName) || possibleName.Contains(enumName))
                            return enumVal;
                    }
                }
                foreach (var enumVal in enumValues)
                {
                    string enumName = enumVal.ToString().ToUpperInvariant();
                    if (enumName.Contains(targetName) || targetName.Contains(enumName))
                        return enumVal;
                }
                return null;
            });
        }

        /// <summary>
        /// 판정 메서드 Prefix 후킹 (OnJudgeParam의 judgeType 조작)
        /// </summary>
        public static void JudgePrefix(MethodBase __originalMethod, object[] __args)
        {
            // 판정 조작이 활성화되어 있고 강제 판정이 설정된 경우
            if (enableJudgeManipulation && forcedJudgeGrade.HasValue)
            {
                try
                {
                    // 파라미터에서 OnJudgeParam 찾기
                    foreach (var arg in __args)
                    {
                        if (arg != null)
                        {
                            Type argType = arg.GetType();

                            // OnJudgeParam 타입인지 확인
                            if (argType.Name == "OnJudgeParam" || argType.FullName.Contains("OnJudgeParam"))
                            {
                                // num 판정이면 조작하지 않음
                                if (IsNumJudgment(arg, argType))
                                {
                                    continue;
                                }

                                FieldInfo judgeTypeField = GetCachedField(argType, "judgeType");
                                if (judgeTypeField != null && judgeTypeField.FieldType.IsEnum)
                                {
                                    object targetVal = GetCachedEnumTarget(judgeTypeField.FieldType, forcedJudgeGrade.Value, allowPartial: false);
                                    if (targetVal != null)
                                    {
                                        judgeTypeField.SetValue(arg, targetVal);
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"판정 조작 중 오류: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 판정 메서드 Postfix 후킹 (판정 조작 및 모니터링)
        /// </summary>
        public static void JudgePostfix(MethodBase __originalMethod, object[] __args, ref object __result)
        {
            try
            {
                // 판정 조작이 활성화되어 있고 강제 판정이 설정된 경우
                if (enableJudgeManipulation && forcedJudgeGrade.HasValue)
                {
                    MethodInfo method = __originalMethod as MethodInfo;
                    if (method != null)
                    {
                        Type returnType = method.ReturnType;

                        // Enum 타입인 경우
                        if (returnType.IsEnum)
                        {
                            try
                            {
                                object targetVal = GetCachedEnumTarget(returnType, forcedJudgeGrade.Value, allowPartial: true);
                                if (targetVal != null)
                                {
                                    __result = targetVal;
                                }
                            }
                            catch (Exception ex)
                            {
                                MelonLogger.Warning($"Enum 변환 실패: {ex.Message}");
                            }
                        }
                        // int 타입인 경우
                        else if (returnType == typeof(int))
                        {
                            int judgeValue = ConvertJudgeGradeToInt(forcedJudgeGrade.Value);
                            __result = judgeValue;
                        }
                        // 다른 타입인 경우도 시도
                        else if (__result != null)
                        {
                            Type resultObjType = __result.GetType();
                            FieldInfo[] fields = GetCachedAllFields(resultObjType);

                            foreach (var field in fields)
                            {
                                if (field.FieldType.IsEnum || field.FieldType == typeof(int))
                                {
                                    try
                                    {
                                        if (field.FieldType.IsEnum)
                                        {
                                            object targetVal = GetCachedEnumTarget(field.FieldType, forcedJudgeGrade.Value, allowPartial: true);
                                            if (targetVal != null)
                                            {
                                                field.SetValue(__result, targetVal);
                                            }
                                        }
                                        else if (field.FieldType == typeof(int))
                                        {
                                            int judgeValue = ConvertJudgeGradeToInt(forcedJudgeGrade.Value);
                                            field.SetValue(__result, judgeValue);
                                        }
                                    }
                                    catch { }
                                }
                            }
                        }
                    }
                }

                // 판정 모니터링
                if (__result == null) return;

                Type resultType = __result.GetType();

                // 판정 등급 추출
                JudgeGrade? grade = ExtractJudgeGrade(__result, resultType);

                if (grade.HasValue)
                {
                    int timeDifference = ExtractTimeDifference(__result, resultType);
                    bool isEarly = ExtractIsEarly(__result, resultType);

                    JudgeResult result = new JudgeResult(grade.Value, timeDifference, isEarly);
                    GRCJudgeMod.GetStatistics().AddJudge(result);

                    MelonLogger.Msg($"[판정] {grade.Value}, 차이: {timeDifference} 샘플, 일찍: {isEarly}");
                }
                else
                {
                    // 판정 등급을 직접 추출할 수 없는 경우, 메서드 이름이나 반환값으로 판단 시도
                    TryExtractFromMethod(__originalMethod, __result, resultType);
                }
            }
            catch
            {
                // 조용히 실패 (너무 많은 로그 방지)
            }
        }
    }
}
