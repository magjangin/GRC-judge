using System;
using System.Reflection;
using MelonLoader;

namespace GRC_judge
{
    public static partial class JudgeHooks
    {
        /// <summary>
        /// 메서드 정보로부터 판정 정보 추출 시도
        /// </summary>
        private static void TryExtractFromMethod(MethodBase method, object result, Type resultType)
        {
            // 반환값이 enum인 경우
            if (resultType.IsEnum)
            {
                string enumValue = result.ToString();
                if (Enum.TryParse<JudgeGrade>(enumValue, true, out JudgeGrade grade))
                {
                    JudgeResult judgeResult = new JudgeResult(grade, 0, false);
                    GRCJudgeMod.GetStatistics().AddJudge(judgeResult);
                    MelonLogger.Msg($"[판정] {grade} (메서드: {method.Name})");
                }
            }
            // 반환값이 정수인 경우 (0=Perfect, 1=Great, 2=Good, 3=Miss 등)
            else if (result is int intValue)
            {
                JudgeGrade? grade = ConvertIntToJudgeGrade(intValue);
                if (grade.HasValue)
                {
                    JudgeResult judgeResult = new JudgeResult(grade.Value, 0, false);
                    GRCJudgeMod.GetStatistics().AddJudge(judgeResult);
                    MelonLogger.Msg($"[판정] {grade.Value} (값: {intValue}, 메서드: {method.Name})");
                }
            }
        }

        /// <summary>
        /// 정수를 JudgeGrade로 변환
        /// </summary>
        private static JudgeGrade? ConvertIntToJudgeGrade(int value)
        {
            // 일반적인 매핑: 0=Perfect, 1=Great, 2=Good, 3=Miss
            switch (value)
            {
                case 0: return JudgeGrade.Perfect;
                case 1: return JudgeGrade.Great;
                case 2: return JudgeGrade.Good;
                case 3: return JudgeGrade.Miss;
                default: return null;
            }
        }

        /// <summary>
        /// 판정 등급 추출
        /// </summary>
        private static JudgeGrade? ExtractJudgeGrade(object result, Type resultType)
        {
            string[] possibleFields = { "Grade", "JudgeGrade", "Result", "JudgeResult", "Type", "JudgeType", "Judge" };

            // Field 검색
            foreach (var fieldName in possibleFields)
            {
                FieldInfo field = GetCachedField(resultType, fieldName);
                if (field != null)
                {
                    object value = field.GetValue(result);
                    if (value != null)
                    {
                        if (TryParseJudgeGrade(value, out JudgeGrade grade))
                            return grade;
                    }
                }
            }

            // Property 검색
            foreach (var propName in possibleFields)
            {
                PropertyInfo prop = GetCachedProperty(resultType, propName);
                if (prop != null)
                {
                    object value = prop.GetValue(result);
                    if (value != null)
                    {
                        if (TryParseJudgeGrade(value, out JudgeGrade grade))
                            return grade;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// JudgeGrade 파싱 시도
        /// </summary>
        private static bool TryParseJudgeGrade(object value, out JudgeGrade grade)
        {
            grade = JudgeGrade.Miss;

            if (value is JudgeGrade directGrade)
            {
                grade = directGrade;
                return true;
            }

            if (value is int intValue)
            {
                JudgeGrade? converted = ConvertIntToJudgeGrade(intValue);
                if (converted.HasValue)
                {
                    grade = converted.Value;
                    return true;
                }
            }

            string valueStr = value.ToString();
            if (Enum.TryParse<JudgeGrade>(valueStr, true, out grade))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 시간 차이 추출
        /// </summary>
        private static int ExtractTimeDifference(object result, Type resultType)
        {
            string[] possibleFields = { "TimeDifference", "Difference", "Delta", "Offset", "Diff", "TimeDiff" };

            foreach (var fieldName in possibleFields)
            {
                FieldInfo field = GetCachedField(resultType, fieldName);
                if (field != null)
                {
                    object value = field.GetValue(result);
                    if (value is int intValue) return intValue;
                    if (value is float floatValue) return (int)floatValue;
                }

                PropertyInfo prop = GetCachedProperty(resultType, fieldName);
                if (prop != null)
                {
                    object value = prop.GetValue(result);
                    if (value is int intValue) return intValue;
                    if (value is float floatValue) return (int)floatValue;
                }
            }

            return 0;
        }

        /// <summary>
        /// 일찍 눌렀는지 여부 추출
        /// </summary>
        private static bool ExtractIsEarly(object result, Type resultType)
        {
            string[] possibleFields = { "IsEarly", "Early", "IsBefore", "Before", "IsTooEarly" };

            foreach (var fieldName in possibleFields)
            {
                FieldInfo field = GetCachedField(resultType, fieldName);
                if (field != null)
                {
                    object value = field.GetValue(result);
                    if (value is bool boolValue) return boolValue;
                }

                PropertyInfo prop = GetCachedProperty(resultType, fieldName);
                if (prop != null)
                {
                    object value = prop.GetValue(result);
                    if (value is bool boolValue) return boolValue;
                }
            }

            return false;
        }

        /// <summary>
        /// num 판정인지 확인
        /// </summary>
        private static bool IsNumJudgment(object onJudgeParam, Type onJudgeParamType)
        {
            if (onJudgeParam == null || onJudgeParamType == null) return false;

            // noteType, noteTypeId, type 등의 필드에서 num 확인
            string[] possibleTypeFields = { "noteType", "NoteType", "noteTypeId", "NoteTypeId", "type", "Type", "note_type", "note_type_id" };

            foreach (var fieldName in possibleTypeFields)
            {
                FieldInfo field = GetCachedField(onJudgeParamType, fieldName);
                if (field != null)
                {
                    try
                    {
                        object value = field.GetValue(onJudgeParam);
                        if (value != null)
                        {
                            string valueStr = value.ToString().ToUpper();
                            // num 판정인지 확인
                            if (valueStr.Contains("NUM") || valueStr == "NUM")
                            {
                                return true;
                            }
                        }
                    }
                    catch { }
                }

                PropertyInfo prop = GetCachedProperty(onJudgeParamType, fieldName);
                if (prop != null && prop.CanRead)
                {
                    try
                    {
                        object value = prop.GetValue(onJudgeParam);
                        if (value != null)
                        {
                            string valueStr = value.ToString().ToUpper();
                            if (valueStr.Contains("NUM") || valueStr == "NUM")
                            {
                                return true;
                            }
                        }
                    }
                    catch { }
                }
            }

            return false;
        }

        /// <summary>
        /// JudgeGrade를 정수로 변환
        /// </summary>
        private static int ConvertJudgeGradeToInt(JudgeGrade grade)
        {
            switch (grade)
            {
                case JudgeGrade.Perfect: return 0;
                case JudgeGrade.Great: return 1;
                case JudgeGrade.Good: return 2;
                case JudgeGrade.Miss: return 3;
                default: return 0;
            }
        }

        /// <summary>
        /// 객체에서 JudgeGrade 파싱 시도 (Enum, int, string 등 다양한 타입 지원)
        /// </summary>
        private static JudgeGrade? TryParseJudgeGradeFromObject(object value)
        {
            if (value == null) return null;

            // 직접 JudgeGrade인 경우
            if (value is JudgeGrade directGrade)
            {
                return directGrade;
            }

            // int인 경우
            if (value is int intValue)
            {
                return ConvertIntToJudgeGrade(intValue);
            }

            // Enum인 경우
            if (value.GetType().IsEnum)
            {
                string enumStr = value.ToString();
                if (Enum.TryParse<JudgeGrade>(enumStr, true, out JudgeGrade grade))
                {
                    return grade;
                }

                // Enum 값이 Perfect, Great, Good, Miss와 유사한지 확인
                string upperStr = enumStr.ToUpper();
                if (upperStr.Contains("PERFECT")) return JudgeGrade.Perfect;
                if (upperStr.Contains("GREAT")) return JudgeGrade.Great;
                if (upperStr.Contains("GOOD")) return JudgeGrade.Good;
                if (upperStr.Contains("MISS") || upperStr.Contains("BAD")) return JudgeGrade.Miss;
            }

            // 문자열인 경우
            string valueStr = value.ToString();
            if (Enum.TryParse<JudgeGrade>(valueStr, true, out JudgeGrade parsedGrade))
            {
                return parsedGrade;
            }

            return null;
        }
    }
}
