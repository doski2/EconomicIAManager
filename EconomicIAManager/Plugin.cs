using BepInEx;
using BepInEx.Logging;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

        void Awake() {
            Log = base.Logger;
            
            // Gestión de rutas y configuración
            configPath = Path.Combine(Paths.ConfigPath, "com.doski.economiacamanager.json");
            config = ModConfig.Load(configPath);
            if (!File.Exists(configPath)) config.Save(configPath);
            
            jsonPath = Path.Combine(Paths.GameRootPath, config.JsonFileName);
            historyPath = Path.Combine(Paths.GameRootPath, "hospital_load_history.txt");
            
            if (File.Exists(historyPath)) {
                try {
                    string[] lines = File.ReadAllLines(historyPath);
                    foreach(var l in lines) {
                        int h;
                        if(int.TryParse(l, out h)) history.Add(h);
                    }
                } catch { }
            }
            Log.LogMessage(string.Format("!!! IA ECONOMICA 1.9.5 [ALERT SYSTEM ACTIVE]: CONFIG CARGADA (Refresco: {0}s) !!!", config.RefreshInterval));
        }

        void Update() {
            timer += UnityEngine.Time.deltaTime;
            if (timer >= config.RefreshInterval) {
                timer = 0f;
                ProcessExport();
            }
        }

        private void ProcessExport() {
            try {
                if(config.EnableDebugLogs) Log.LogInfo("Capturando estado...");
                HospitalSnapshot snap = DataExporter.CaptureState();
                if (snap == null) return;

                int currentPats = 0;
                foreach(var d in snap.departments) currentPats += d.patients;
                
                history.Add(currentPats);
                if (history.Count > config.MaxHistoryEntries) history.RemoveAt(0);
                
                snap.load_history = history;
                File.WriteAllLines(historyPath, history.ConvertAll(i => i.ToString()).ToArray());

                string json = SerializeJson(snap);
                File.WriteAllText(jsonPath, json);
            } catch (Exception e) {
                Log.LogError("Export Error: " + e.Message);
            }
        }

        private string SerializeJson(HospitalSnapshot s) {
            List<string> deptsJson = new List<string>();
            foreach(var d in s.departments) {
                deptsJson.Add(string.Format("{{\"name\":\"{0}\",\"staff\":{1},\"clinical_staff\":{2},\"administrative_staff\":{3},\"staff_day\":{4},\"staff_night\":{5},\"doctors_day\":{6},\"doctors_night\":{7},\"nurses_day\":{8},\"nurses_night\":{9},\"lab_specialists_day\":{10},\"lab_specialists_night\":{11},\"admin_day\":{12},\"admin_night\":{13},\"patients\":{14},\"ratio\":{15:0.00},\"status\":\"{16}\",\"max_wait_time\":{17:0.00},\"avg_wait_time\":{18:0.00},\"waiting_patients\":{19},\"critical_patient_id\":\"{20}\",\"income_today\":{21},\"wages_today\":{22},\"treated_today\":{23},\"untreated_today\":{24},\"dead_today\":{25},\"satisfaction_today\":{26:0.00}}}", 
                    d.name, d.staff, d.clinical_staff, d.administrative_staff, d.staff_day, d.staff_night, d.doctors_day, d.doctors_night, d.nurses_day, d.nurses_night, d.lab_specialists_day, d.lab_specialists_night, d.admin_day, d.admin_night, d.patients, d.ratio, d.status, d.max_wait_time, d.avg_wait_time, d.waiting_patients, d.critical_patient_id, d.income_today, d.wages_today, d.treated_today, d.untreated_today, d.dead_today, d.satisfaction_today));
            }
            return string.Format("{{\"hospital_balance\":{0},\"game_time\":\"{1}\",\"precise_hour\":{2:0.00},\"pharmacy_waiting\":{3},\"load_history\":[{4}],\"departments\":[{5}]}}",
                s.hospital_balance, s.game_time, s.precise_hour, s.pharmacy_waiting, string.Join(",", history.ConvertAll(i => i.ToString()).ToArray()), string.Join(",", deptsJson.ToArray()));
        }
    }
}
