using BepInEx;
using BepInEx.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomicIAManager.Models;
using EconomicIAManager.Utils;

namespace EconomicIAManager
{
    // Version 1.9.5 - Desglose de personal por tipo, NaN fix, ratio clinico
    [BepInPlugin("com.doski.economiacamanager", "Economic IA Manager", "1.9.5")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private float timer = 5f;
        private string configPath;
        private string jsonPath;
        private string historyPath;
        private List<int> history = new List<int>();
        private ModConfig config;
        private DoctorAgent doctor;
        private int lastKnownDay = -1;
        private HospitalSnapshot lastSnapshot = null;
        private Dictionary<string, List<RoomDailySummary>> lastRoomsByDept = null;

        void Awake() {
            Log = base.Logger;

            configPath = Path.Combine(Paths.ConfigPath, "com.doski.economiacamanager.json");
            config = ModConfig.Load(configPath);
            if (!File.Exists(configPath)) config.Save(configPath);

            // Prevent path traversal: only allow a plain filename, no directories
            string safeFileName = Path.GetFileName(config.JsonFileName);
            if (string.IsNullOrEmpty(safeFileName)) safeFileName = "hospital_state.json";
            jsonPath = Path.Combine(Paths.GameRootPath, safeFileName);
            historyPath = Path.Combine(Paths.GameRootPath, "hospital_load_history.txt");

            doctor = new DoctorAgent(Paths.GameRootPath, config.PythonPath, config.DoctorAgentScript,
                config.DoctorMaxOrders);

            if (File.Exists(historyPath)) {
                try {
                    string[] lines = File.ReadAllLines(historyPath);
                    foreach (var l in lines) {
                        int h;
                        if (int.TryParse(l, out h)) history.Add(h);
                    }
                } catch (Exception e) {
                    Log.LogWarning("Could not load history: " + e.Message);
                }
            }
            Log.LogMessage(string.Format("!!! IA ECONOMICA 1.9.5 [ALERT SYSTEM ACTIVE]: CONFIG CARGADA (Refresco: {0}s) !!!", config.RefreshInterval));
        }

        void Update() {
            if (!config.Enabled) return;

            // Agente médico: F9 enciende o apaga el modo automático, F11 suelta a todos
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.F9)) doctor.ToggleAutomatic();
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.F11)) doctor.ReleaseAll();
            doctor.Tick(UnityEngine.Time.unscaledDeltaTime);

            timer += UnityEngine.Time.deltaTime;
            if (timer >= config.RefreshInterval) {
                timer = 0f;
                ProcessExport();
            }
        }

        void OnGUI() {
            string text = doctor.StatusText;
            if (doctor.HasCodeBlue) UnityEngine.GUI.color = new UnityEngine.Color(1f, 0.45f, 0.45f);
            if (text.Length > 0)
                UnityEngine.GUI.Box(new UnityEngine.Rect(UnityEngine.Screen.width / 2 - 400, 40, 800,
                    10 + 16 * text.Split('\n').Length), text);
        }

        private void ProcessExport() {
            try {
                if (config.EnableDebugLogs) Log.LogInfo("Capturando estado...");
                HospitalSnapshot snap = DataExporter.CaptureState(config.AbandonWarningThreshold);
                if (snap == null) return;

                // On day change, export summary from the PREVIOUS tick's snapshot
                // (game stats are already reset on the new day)
                int currentDay = snap.day_number;
                if (lastKnownDay >= 0 && currentDay != lastKnownDay && lastSnapshot != null) {
                    TriggerDailySummary(lastSnapshot, lastKnownDay, lastRoomsByDept);
                }

                int currentPats = 0;
                foreach (var d in snap.departments) currentPats += d.patients;

                history.Add(currentPats);
                if (history.Count > config.MaxHistoryEntries) history.RemoveAt(0);

                snap.load_history = history;

                try {
                    File.WriteAllLines(historyPath, history.ConvertAll(i => i.ToString()).ToArray());
                } catch (Exception e) {
                    Log.LogWarning("Could not write load history: " + e.Message);
                }

                WriteJsonAtomic(jsonPath, SerializeJson(snap));

                // Cache for next tick's day-change detection
                lastSnapshot = snap;
                lastRoomsByDept = DataExporter.CaptureAllDepartmentRooms();
                lastKnownDay = currentDay;
            } catch (Exception e) {
                Log.LogError("Export Error: " + e.Message);
            }
        }

        private void TriggerDailySummary(HospitalSnapshot completedDaySnap, int day,
            Dictionary<string, List<RoomDailySummary>> roomsByDept) {
            try {
                HospitalDailySummary summary = DataExporter.BuildDailySummaryFromSnapshot(
                    completedDaySnap, day, roomsByDept);
                if (summary == null) return;
                string summaryPath = Path.Combine(Paths.GameRootPath,
                    string.Format("hospital_daily_summary_{0:D4}.json", day));
                WriteJsonAtomic(summaryPath, SerializeDailySummary(summary));
                if (config.EnableDebugLogs) Log.LogInfo("Daily summary saved for day " + day);
            } catch (Exception e) {
                Log.LogError("Daily summary error: " + e.Message);
            }
        }

        // Atomic write: write to .tmp then rename so readers never see a partial file
        internal static void WriteJsonAtomic(string path, string json) {
            string tempPath = path + ".tmp";
            // UTF-8 sin BOM: json.load de Python rechaza el BOM
            File.WriteAllText(tempPath, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tempPath, path);
        }

        // JSON string escaping — handles quotes, backslashes, control chars
        internal static string EscapeJson(string s) {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s) {
                switch (c) {
                    case '"':  sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n");  break;
                    case '\r': sb.Append("\\r");  break;
                    case '\t': sb.Append("\\t");  break;
                    default:
                        if (c < 0x20) sb.AppendFormat("\\u{0:x4}", (int)c);
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private string SerializeJson(HospitalSnapshot s) {
            var ic = CultureInfo.InvariantCulture;
            List<string> deptsJson = new List<string>();
            foreach (var d in s.departments) {
                deptsJson.Add(string.Format(ic,
                    "{{\"name\":\"{0}\",\"staff\":{1},\"clinical_staff\":{2},\"administrative_staff\":{3}," +
                    "\"staff_day\":{4},\"staff_night\":{5},\"doctors_day\":{6},\"doctors_night\":{7}," +
                    "\"nurses_day\":{8},\"nurses_night\":{9},\"lab_specialists_day\":{10},\"lab_specialists_night\":{11}," +
                    "\"admin_day\":{12},\"admin_night\":{13},\"patients\":{14},\"ratio\":{15:0.00}," +
                    "\"status\":\"{16}\",\"max_wait_time\":{17:0.00},\"avg_wait_time\":{18:0.00}," +
                    "\"waiting_patients\":{19},\"critical_patient_id\":\"{20}\",\"income_today\":{21}," +
                    "\"wages_today\":{22},\"treated_today\":{23},\"untreated_today\":{24}," +
                    "\"dead_today\":{25},\"satisfaction_today\":{26:0.00}}}",
                    EscapeJson(d.name), d.staff, d.clinical_staff, d.administrative_staff,
                    d.staff_day, d.staff_night, d.doctors_day, d.doctors_night,
                    d.nurses_day, d.nurses_night, d.lab_specialists_day, d.lab_specialists_night,
                    d.admin_day, d.admin_night, d.patients, d.ratio,
                    EscapeJson(d.status), d.max_wait_time, d.avg_wait_time,
                    d.waiting_patients, EscapeJson(d.critical_patient_id), d.income_today,
                    d.wages_today, d.treated_today, d.untreated_today,
                    d.dead_today, d.satisfaction_today));
            }
            List<int> loadHist = (s.load_history != null) ? s.load_history : history;
            return string.Format(ic,
                "{{\"hospital_balance\":{0},\"game_time\":\"{1}\",\"precise_hour\":{2:0.00}," +
                "\"pharmacy_waiting\":{3},\"day_number\":{4}," +
                "\"thresholds\":{{\"abandon_warning\":{5:0.0},\"ratio_high\":{6:0.0},\"ratio_critical\":{7:0.0}," +
                "\"satisfaction_low\":{8:0.0},\"low_balance\":{9:0.0}}}," +
                "\"load_history\":[{10}],\"departments\":[{11}]}}",
                s.hospital_balance, EscapeJson(s.game_time), s.precise_hour,
                s.pharmacy_waiting, s.day_number,
                config.AbandonWarningThreshold,
                AnalysisThresholds.RatioHigh, AnalysisThresholds.RatioCritical,
                AnalysisThresholds.SatisfactionLow, AnalysisThresholds.LowBalance,
                string.Join(",", loadHist.ConvertAll(i => i.ToString()).ToArray()),
                string.Join(",", deptsJson.ToArray()));
        }

        private string SerializeDailySummary(HospitalDailySummary s) {
            var ic = CultureInfo.InvariantCulture;
            List<string> deptsJson = new List<string>();
            foreach (var d in s.departments) {
                // Serialize per-room stats
                List<string> roomsJson = new List<string>();
                if (d.rooms != null) {
                    foreach (var r in d.rooms) {
                        roomsJson.Add(string.Format(ic,
                            "{{\"name\":\"{0}\",\"patients_treated\":{1},\"patients_dead\":{2}," +
                            "\"avg_wait_time\":{3:0.00},\"satisfaction\":{4:0.00},\"status\":\"{5}\"}}",
                            EscapeJson(r.name), r.patients_treated, r.patients_dead,
                            r.avg_wait_time, r.satisfaction, EscapeJson(r.status)));
                    }
                }
                deptsJson.Add(string.Format(ic,
                    "{{\"name\":\"{0}\",\"staff_day\":{1},\"staff_night\":{2},\"staff_total\":{3}," +
                    "\"treated_patients\":{4},\"untreated_patients\":{5},\"dead_patients\":{6}," +
                    "\"wrongly_diagnosed\":{7},\"treated_percentage\":{8:0.0000}," +
                    "\"income_clinic\":{9},\"income_hospitalization\":{10},\"income_food\":{11},\"income_total\":{12}," +
                    "\"wages_clinic\":{13},\"wages_hospitalization\":{14},\"expenses_building\":{15}," +
                    "\"expenses_ambulance\":{16},\"expenses_total\":{17},\"profit\":{18}," +
                    "\"satisfaction_patients\":{19:0.00},\"satisfaction_staff\":{20:0.00}," +
                    "\"reputation\":{21:0.00},\"avg_wait_time\":{22:0.00},\"avg_ratio\":{23:0.00}," +
                    "\"health_status\":\"{24}\",\"rooms\":[{25}]}}",
                    EscapeJson(d.name), d.staff_day, d.staff_night, d.staff_total,
                    d.treated_patients, d.untreated_patients, d.dead_patients,
                    d.wrongly_diagnosed, d.treated_percentage,
                    d.income_clinic, d.income_hospitalization, d.income_food, d.income_total,
                    d.wages_clinic, d.wages_hospitalization, d.expenses_building,
                    d.expenses_ambulance, d.expenses_total, d.profit,
                    d.satisfaction_patients, d.satisfaction_staff,
                    d.reputation, d.avg_wait_time, d.avg_ratio,
                    EscapeJson(d.health_status),
                    string.Join(",", roomsJson.ToArray())));
            }
            var o = s.overall;
            return string.Format(ic,
                "{{\"date\":\"{0}\",\"day_number\":{1},\"hospital_balance\":{2}," +
                "\"overall\":{{\"total_income\":{3},\"total_wages\":{4},\"total_expenses\":{5}," +
                "\"daily_profit\":{6},\"total_patients_treated\":{7},\"total_patients_abandoned\":{8}," +
                "\"total_deaths\":{9},\"reputation_change\":{10:0.00}}}," +
                "\"departments\":[{11}]}}",
                EscapeJson(s.date), s.day_number, s.hospital_balance,
                o.total_income, o.total_wages, o.total_expenses,
                o.daily_profit, o.total_patients_treated, o.total_patients_abandoned,
                o.total_deaths, o.reputation_change,
                string.Join(",", deptsJson.ToArray()));
        }
    }
}
