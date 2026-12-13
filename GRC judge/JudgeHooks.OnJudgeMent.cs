using System;
using System.Reflection;
using MelonLoader;

namespace GRC_judge
{
    public static partial class JudgeHooks
    {
        /// <summary>
        /// onJudgeMent 메서드 Prefix 후킹 (OnJudgeParam의 judgeType 조작)
        /// </summary>
        public static void OnJudgeMentPrefix(MethodBase __originalMethod, object[] __args)
        {
            // 파라미터에서 OnJudgeParam 찾기
            object onJudgeParam = null;
            Type onJudgeParamType = null;

            if (__args != null)
            {
                foreach (var arg in __args)
                {
                    if (arg != null)
                    {
                        Type argType = arg.GetType();

                        if (argType.Name == "OnJudgeParam" ||
                            argType.FullName != null && argType.FullName.Contains("OnJudgeParam") ||
                            argType.Name.Contains("Judge") && argType.Name.Contains("Param"))
                        {
                            onJudgeParam = arg;
                            onJudgeParamType = argType;
                            break;
                        }
                    }
                }
            }

            // 판정 조작이 활성화되어 있고 강제 판정이 설정된 경우
            if (enableJudgeManipulation && forcedJudgeGrade.HasValue && onJudgeParam != null)
            {
                // num 판정이면 조작하지 않음
                if (IsNumJudgment(onJudgeParam, onJudgeParamType))
                {
                    return;
                }

                try
                {
                    bool manipulationSuccess = false;

                    // 1. 필드에서 조작 시도
                    string[] possibleFieldNames = {
                        "judgeType", "JudgeType", "judge_type", "type", "Type",
                        "result", "Result", "judge", "Judge", "grade", "Grade",
                        "judgeGrade", "JudgeGrade", "judgeResult", "JudgeResult"
                    };

                    foreach (var fieldName in possibleFieldNames)
                    {
                        FieldInfo field = GetCachedField(onJudgeParamType, fieldName);
                        if (field != null)
                        {
                            Type fieldType = field.FieldType;

                            if (fieldType.IsEnum)
                            {
                                object targetVal = GetCachedEnumTarget(fieldType, forcedJudgeGrade.Value, allowPartial: true);
                                if (targetVal != null)
                                {
                                    field.SetValue(onJudgeParam, targetVal);
                                    manipulationSuccess = true;
                                }
                            }
                            else if (fieldType == typeof(int))
                            {
                                int judgeValue = ConvertJudgeGradeToInt(forcedJudgeGrade.Value);
                                field.SetValue(onJudgeParam, judgeValue);
                                manipulationSuccess = true;
                            }

                            if (manipulationSuccess) break;
                        }
                    }

                    // 2. 프로퍼티에서도 조작 시도
                    if (!manipulationSuccess)
                    {
                        foreach (var propName in possibleFieldNames)
                        {
                            PropertyInfo prop = GetCachedProperty(onJudgeParamType, propName);
                            if (prop != null && prop.CanWrite)
                            {
                                Type propType = prop.PropertyType;

                                if (propType.IsEnum)
                                {
                                    object targetVal = GetCachedEnumTarget(propType, forcedJudgeGrade.Value, allowPartial: true);
                                    if (targetVal != null)
                                    {
                                        prop.SetValue(onJudgeParam, targetVal);
                                        manipulationSuccess = true;
                                    }
                                }
                                else if (propType == typeof(int))
                                {
                                    int judgeValue = ConvertJudgeGradeToInt(forcedJudgeGrade.Value);
                                    prop.SetValue(onJudgeParam, judgeValue);
                                    manipulationSuccess = true;
                                }

                                if (manipulationSuccess) break;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"onJudgeMent 판정 조작 중 오류: {ex}");
                }
            }
        }

        /// <summary>
        /// onJudgeMent 메서드 Postfix 후킹 (OnJudgeParam에서 판정 정보 추출 및 모니터링)
        /// </summary>
        public static void OnJudgeMentPostfix(MethodBase __originalMethod, object[] __args)
        {
            try
            {
                // 파라미터에서 OnJudgeParam 찾기
                object onJudgeParam = null;
                foreach (var arg in __args)
                {
                    if (arg != null)
                    {
                        Type argType = arg.GetType();
                        if (argType.Name == "OnJudgeParam" || argType.FullName.Contains("OnJudgeParam"))
                        {
                            onJudgeParam = arg;
                            break;
                        }
                    }
                }

                if (onJudgeParam == null) return;

                // num 판정이면 조작하지 않음
                Type paramObjType = onJudgeParam.GetType();
                if (IsNumJudgment(onJudgeParam, paramObjType))
                {
                    return;
                }

                // Postfix에서도 다시 조작 시도 (Prefix에서 실패했을 경우를 대비)
                if (enableJudgeManipulation && forcedJudgeGrade.HasValue)
                {
                    FieldInfo[] fields = GetCachedAllFields(paramObjType);

                    foreach (var field in fields)
                    {
                        if (field.FieldType.IsEnum)
                        {
                            try
                            {
                                object targetVal = GetCachedEnumTarget(field.FieldType, forcedJudgeGrade.Value, allowPartial: true);
                                if (targetVal != null)
                                {
                                    field.SetValue(onJudgeParam, targetVal);
                                }
                            }
                            catch { }
                        }
                    }
                }

                Type paramType = onJudgeParam.GetType();

                // judgeType 필드에서 판정 등급 추출
                FieldInfo judgeTypeField = GetCachedField(paramType, "judgeType");
                if (judgeTypeField != null)
                {
                    object judgeTypeValue = judgeTypeField.GetValue(onJudgeParam);
                    if (judgeTypeValue != null)
                    {
                        JudgeGrade? grade = TryParseJudgeGradeFromObject(judgeTypeValue);

                        if (grade.HasValue)
                        {
                            // 시간 차이 추출 시도
                            int timeDifference = 0;
                            bool isEarly = false;

                            // OnJudgeParam에서 시간 관련 필드 찾기
                            FieldInfo[] fields = GetCachedAllFields(paramType);
                            foreach (var field in fields)
                            {
                                string fieldName = field.Name.ToLower();
                                if (fieldName.Contains("time") || fieldName.Contains("diff") || fieldName.Contains("delta"))
                                {
                                    object value = field.GetValue(onJudgeParam);
                                    if (value is int intVal) timeDifference = Math.Abs(intVal);
                                    else if (value is float floatVal) timeDifference = (int)Math.Abs(floatVal);
                                }
                                else if (fieldName.Contains("early") || fieldName.Contains("before"))
                                {
                                    object value = field.GetValue(onJudgeParam);
                                    if (value is bool boolVal) isEarly = boolVal;
                                }
                            }

                            JudgeResult result = new JudgeResult(grade.Value, timeDifference, isEarly);
                            GRCJudgeMod.GetStatistics().AddJudge(result);

                            if (GRCJudgeMod.DebugMod)
                            {
                                MelonLogger.Msg($"[판정] onJudgeMent -> {grade.Value}, 차이: {timeDifference} 샘플, 일찍: {isEarly}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // 조용히 실패 (너무 많은 로그 방지)
                MelonLogger.Warning($"onJudgeMent 후킹 중 오류: {ex.Message}");
            }
        }
    }
}
