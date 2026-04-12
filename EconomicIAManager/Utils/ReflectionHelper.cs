using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;

namespace EconomicIAManager.Utils
{
    public static class ReflectionHelper
    {
        private static ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("EIAM_Reflect");
        private static Dictionary<string, FieldInfo> _fieldCache = new Dictionary<string, FieldInfo>();
        private static Dictionary<string, MethodInfo> _methodCache = new Dictionary<string, MethodInfo>();
        private static Dictionary<string, PropertyInfo> _propCache = new Dictionary<string, PropertyInfo>();

        public static object GetFieldValue(object obj, string name) {
            if (obj == null) return null;
            string key = obj.GetType().FullName + "." + name;
            FieldInfo f;
            if (!_fieldCache.TryGetValue(key, out f)) {
                f = obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                if (f == null && obj.GetType().BaseType != null) 
                    f = obj.GetType().BaseType.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
                _fieldCache[key] = f;
            }
            return (f != null) ? f.GetValue(obj) : null;
        }

        public static object GetPropertyValue(object obj, string name) {
            if (obj == null) return null;
            string key = obj.GetType().FullName + "." + name;
            PropertyInfo p;
            if (!_propCache.TryGetValue(key, out p)) {
                p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                _propCache[key] = p;
            }
            return (p != null) ? p.GetValue(obj, null) : null;
        }

        public static int GetCount(object target, string fName) {
            if (target == null) return 0;
            object val = GetFieldValue(target, fName);
            if (val == null) return 0;
            ICollection c = val as ICollection;
            if (c != null) return c.Count;
            if (val is IEnumerable) {
                int count = 0;
                foreach (object item in (IEnumerable)val) count++;
                return count;
            }
            return 0;
        }

        public static void CountStaffByShift(object persistentData, string fieldName, ref int dDay, ref int dNight) {
            object listObj = GetFieldValue(persistentData, fieldName);
            IEnumerable list = listObj as IEnumerable;
            if (list == null) return;

            foreach (object item in list) {
                if (item == null) continue;
                object employee = GetEntityFromPointer(item);
                if (employee != null) {
                    object empComp = GetEmployeeComponent(employee);
                    if (empComp != null) {
                        object state = GetFieldValue(empComp, "m_state");
                        if (state != null) {
                            object shiftVal = GetFieldValue(state, "m_shift");
                            if (shiftVal != null) {
                                string shiftStr = shiftVal.ToString().ToUpper();
                                if (shiftStr.Contains("DAY") || shiftStr == "0") dDay++;
                                else if (shiftStr.Contains("NIGHT") || shiftStr == "1") dNight++;
                                else dDay++;
                            }
                        }
                    }
                }
            }
        }

        public static object GetEntityFromPointer(object pointer) {
            if (pointer == null) return null;
            object ent = GetFieldValue(pointer, "m_entity");
            if (ent != null) return ent;
            string mKey = pointer.GetType().FullName + ".GetEntity";
            MethodInfo m;
            if (!_methodCache.TryGetValue(mKey, out m)) {
                m = pointer.GetType().GetMethod("GetEntity", BindingFlags.Public | BindingFlags.Instance);
                _methodCache[mKey] = m;
            }
            try { return (m != null) ? m.Invoke(pointer, null) : null; }
            catch { return null; }
        }

        public static object GetBehaviorPatient(object entity) {
            if (entity == null) return null;
            IEnumerable components = GetFieldValue(entity, "m_components") as IEnumerable;
            if (components != null) {
                foreach (object c in components) {
                    if (c != null && c.GetType().Name.Contains("BehaviorPatient") && !c.GetType().Name.Contains("BehaviorPatientStateData")) return c;
                }
            }
            return null;
        }

        private static object GetEmployeeComponent(object entity) {
            IEnumerable components = GetFieldValue(entity, "m_components") as IEnumerable;
            if (components != null) {
                foreach (object c in components) {
                    if (c != null && c.GetType().Name.Contains("EmployeeComponent")) return c;
                }
            }
            return null;
        }
    }
}
