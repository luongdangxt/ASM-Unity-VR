using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanielLuong.StorySystem.Core
{
    /// <summary>
    /// Quản lý biến runtime cho Story System.
    /// Không còn là MonoBehaviour — được Controller khởi tạo trực tiếp.
    /// </summary>
    public class VariablesManager
    {
        private Dictionary<string, object> _globalVariables = new Dictionary<string, object>();

        public void SetVariable(string name, object value)
        {
            _globalVariables[name] = value;
        }

        public void ResetAll()
        {
            _globalVariables.Clear();
        }

        public object GetVariable(string name)
        {
            if (_globalVariables.TryGetValue(name, out object value))
            {
                return value;
            }
            return null;
        }

        public bool CheckCondition(string variableName, string op, object targetValue)
        {
            object currentValue = GetVariable(variableName);
            if (currentValue == null) return false;

            try
            {
                // Kiểm tra kiểu dữ liệu để so sánh
                if (currentValue is long || currentValue is int || currentValue is float || currentValue is double)
                {
                    double v1 = Convert.ToDouble(currentValue);
                    double v2 = Convert.ToDouble(targetValue);

                    switch (op)
                    {
                        case ">=": return v1 >= v2;
                        case "<=": return v1 <= v2;
                        case ">": return v1 > v2;
                        case "<": return v1 < v2;
                        case "==": return v1 == v2;
                        case "!=": return v1 != v2;
                    }
                }
                else if (currentValue is string s1 && targetValue is string s2)
                {
                    if (op == "==") return s1 == s2;
                    if (op == "!=") return s1 != s2;
                }
                else if (currentValue is bool b1 && targetValue is bool b2)
                {
                    if (op == "==") return b1 == b2;
                    if (op == "!=") return b1 != b2;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[VariablesManager] Condition check error: {e.Message}");
            }

            return false;
        }
    }
}
