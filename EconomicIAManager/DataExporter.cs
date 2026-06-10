using Lopital;
using System;
using System.Collections;
using System.Collections.Generic;
using EconomicIAManager.Models;
using EconomicIAManager.Utils;

namespace EconomicIAManager
{
    public static class DataExporter
    {
        public static HospitalSnapshot CaptureState(float abandonThreshold = 6.0f)
        {
            try {
                Hospital hospital = Hospital.Instance;
                if (hospital == null || hospital.m_state == null) return null;

                HospitalSnapshot snap = new HospitalSnapshot();
                
                // 1. Balance
                if (hospital.m_state.m_budget != null) {
                    object bal = ReflectionHelper.GetFieldValue(hospital.m_state.m_budget, "m_currentBalance");
                    snap.hospital_balance = (bal != null) ? Convert.ToInt64(bal) : 0;
                }

                // 1b. Farmacia - pacientes en espera (v1.9.6)
                object hospStatus = ReflectionHelper.GetFieldValue(hospital, "m_currentHospitalStatus");
                if (hospStatus != null) {
                    object pharmObj = ReflectionHelper.GetFieldValue(hospStatus, "m_patientsWaitingForPharmacy");
                    snap.pharmacy_waiting = (pharmObj != null) ? Convert.ToInt32(pharmObj) : 0;
                }

                // 2. Tiempo y número de día
                DayTime dt = DayTime.Instance;
                if (dt != null) {
                    object timeObj = ReflectionHelper.GetFieldValue(dt, "m_persistentData");
                    if (timeObj != null) {
                        object rawHours = ReflectionHelper.GetFieldValue(timeObj, "m_currentTimeHours");
                        if (rawHours != null) {
                            double totalHours = Convert.ToDouble(rawHours);
                            int h = (int)Math.Floor(totalHours) % 24;
                            int m = (int)Math.Floor((totalHours - Math.Floor(totalHours)) * 60);
                            snap.game_time = string.Format("{0:00}:{1:00}", h, m);
                            snap.precise_hour = (float)totalHours;
                        }
                        object dayNum = ReflectionHelper.GetFieldValue(timeObj, "m_day");
                        if (dayNum != null) snap.day_number = Convert.ToInt32(dayNum);
                    }
                }

                // 3. Departamentos
                snap.departments = new List<DepartmentData>();
                IList depts = hospital.m_departments as IList;
                
                if (depts != null && depts.Count > 0) {
                    foreach (object deptObj in depts) {
                        if (deptObj == null) continue;
                        
                        object pData = ReflectionHelper.GetFieldValue(deptObj, "m_departmentPersistentData");
                        if (pData == null) continue;

                        DepartmentData d = new DepartmentData();
                        
                        // ID y Nombre
                        try {
                            object deptTypePointer = ReflectionHelper.GetFieldValue(pData, "m_departmentType");
                            if (deptTypePointer != null) {
                                object idObj = ReflectionHelper.GetFieldValue(deptTypePointer, "m_id");
                                if (idObj != null) {
                                    d.name = StringTable.GetInstance().GetLocalizedText(idObj.ToString());
                                }
                            }
                        } catch { d.name = "Unknown"; }
                        
                        // Datos de Espera (Alerta Abandono - v1.9.1)
                        d.max_wait_time = 0f;
                        d.avg_wait_time = 0f;
                        d.waiting_patients = 0;
                        d.critical_patient_id = "NONE";
                        d.patients = ReflectionHelper.GetCount(pData, "m_patients");

                        float totalWaitTime = 0f;
                        int waitingPatients = 0;
                        
                        IList patientList = ReflectionHelper.GetFieldValue(pData, "m_patients") as IList;
                        if (patientList != null) {
                            foreach (object pPtr in patientList) {
                                object entity = ReflectionHelper.GetEntityFromPointer(pPtr);
                                if (entity == null) continue;
                                
                                object bPatient = ReflectionHelper.GetBehaviorPatient(entity);
                                if (bPatient == null) continue;

                                object pState = ReflectionHelper.GetFieldValue(bPatient, "m_state");
                                if (pState == null) continue;

                                object waitObj = ReflectionHelper.GetFieldValue(pState, "m_continuousWaitingTime");
                                if (waitObj == null) waitObj = ReflectionHelper.GetFieldValue(pState, "m_waitingTime");

                                if (waitObj != null) {
                                    float waitValue = (float)Convert.ToDouble(waitObj);
                                    // Only count patients actively waiting (waitValue > 0)
                                    if (waitValue > 0f) {
                                        // Convert from minutes to hours (game uses minutes)
                                        float waitInHours = waitValue / 60f;

                                        totalWaitTime += waitInHours;
                                        waitingPatients++;

                                        if (waitInHours > d.max_wait_time) {
                                            d.max_wait_time = waitInHours;
                                            // Try to get a meaningful patient identifier
                                            object nameObj = ReflectionHelper.GetFieldValue(entity, "m_name");
                                            if (nameObj == null) nameObj = ReflectionHelper.GetFieldValue(entity, "m_entityId");
                                            d.critical_patient_id = (nameObj != null) ? nameObj.ToString() : "PAT_" + entity.GetHashCode();
                                        }
                                    }
                                }
                            }
                        }
                        
                        // Calcular promedio de espera
                        d.waiting_patients = waitingPatients;
                        d.avg_wait_time = (waitingPatients > 0) ? (totalWaitTime / waitingPatients) : 0f;

                        // Estadísticas Finales del Turno/Dia (v1.9.0 - Completo para IA)
                        d.income_today = 0;
                        d.wages_today = 0;
                        d.treated_today = 0;
                        d.untreated_today = 0;
                        d.dead_today = 0;
                        d.satisfaction_today = 0.5f;
                        
                        object stats = ReflectionHelper.GetFieldValue(pData, "m_todaysStatistics");
                        if (stats != null) {
                            try {
                                // Sum each income component independently so a single null does not zero the total
                                object incClinicObj = ReflectionHelper.GetFieldValue(stats, "m_incomeClinic");
                                object incHospObj   = ReflectionHelper.GetFieldValue(stats, "m_incomeHospitalization");
                                d.income_today = (incClinicObj != null ? Convert.ToInt64(incClinicObj) : 0L)
                                              + (incHospObj   != null ? Convert.ToInt64(incHospObj)   : 0L);

                                object wageClinicObj = ReflectionHelper.GetFieldValue(stats, "m_wagesClinic");
                                object wageHospObj   = ReflectionHelper.GetFieldValue(stats, "m_wagesHospitalization");
                                d.wages_today = (wageClinicObj != null ? Convert.ToInt64(wageClinicObj) : 0L)
                                             + (wageHospObj   != null ? Convert.ToInt64(wageHospObj)   : 0L);
                                
                                object treatedObj = ReflectionHelper.GetFieldValue(stats, "m_treatedPatients");
                                if (treatedObj != null) {
                                    d.treated_today = Convert.ToInt32(treatedObj);
                                }
                                
                                object untreatedObj = ReflectionHelper.GetFieldValue(stats, "m_untreatedPatients");
                                if (untreatedObj != null) {
                                    d.untreated_today = Convert.ToInt32(untreatedObj);
                                }
                                
                                object deadObj = ReflectionHelper.GetFieldValue(stats, "m_deadPatients");
                                if (deadObj != null) {
                                    d.dead_today = Convert.ToInt32(deadObj);
                                }
                                
                                object satObj = ReflectionHelper.GetFieldValue(stats, "m_averageSatisfactionPatients");
                                if (satObj != null) {
                                    float satValue = (float)Convert.ToDouble(satObj);
                                    // Proteger contra NaN cuando no hay pacientes
                                    d.satisfaction_today = float.IsNaN(satValue) ? 0.0f : satValue;
                                }
                            } catch (Exception ex) {
                                if (Plugin.Log != null) Plugin.Log.LogError("Stats extraction error: " + ex.Message);
                            }
                        }

                        // Personal (v1.9.5 - Desglose por tipo de empleado)
                        int doctorsDay = 0, doctorsNight = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_doctors", ref doctorsDay, ref doctorsNight);
                        
                        int nursesDay = 0, nursesNight = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_nurses", ref nursesDay, ref nursesNight);
                        
                        int labSpecDay = 0, labSpecNight = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_labSpecialists", ref labSpecDay, ref labSpecNight);
                        
                        int adminDay = 0, adminNight = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_civilianEmployees", ref adminDay, ref adminNight);
                        
                        // Asignar desglose
                        d.doctors_day = doctorsDay;
                        d.doctors_night = doctorsNight;
                        d.nurses_day = nursesDay;
                        d.nurses_night = nursesNight;
                        d.lab_specialists_day = labSpecDay;
                        d.lab_specialists_night = labSpecNight;
                        d.admin_day = adminDay;
                        d.admin_night = adminNight;
                        
                        // Totales
                        d.staff_day = doctorsDay + nursesDay + labSpecDay;
                        d.staff_night = doctorsNight + nursesNight + labSpecNight;
                        d.clinical_staff = d.staff_day + d.staff_night;
                        d.administrative_staff = adminDay + adminNight;
                        d.staff = d.clinical_staff + d.administrative_staff;
                        
                        d.ratio = (d.clinical_staff > 0) ? (float)d.patients / d.clinical_staff : (float)d.patients;
                        
                        if (d.max_wait_time > abandonThreshold) d.status = "CRITICAL_WAIT";
                        else d.status = (d.ratio > 3.0f) ? "OVERLOADED" : "OK";

                        snap.departments.Add(d);
                    }
                }
                return snap;
            } catch (Exception e) {
                if (Plugin.Log != null) Plugin.Log.LogError("CaptureState Error: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Captura el resumen completo del día para análisis histórico (v1.9.0)
        /// </summary>
        public static HospitalDailySummary CaptureDailySummary()
        {
            try {
                Hospital hospital = Hospital.Instance;
                if (hospital == null || hospital.m_state == null) return null;

                HospitalDailySummary summary = new HospitalDailySummary();
                
                // Fecha
                DayTime dt = DayTime.Instance;
                if (dt != null) {
                    object dayObj = ReflectionHelper.GetFieldValue(dt, "m_persistentData");
                    if (dayObj != null) {
                        object dayNum = ReflectionHelper.GetFieldValue(dayObj, "m_day");
                        if (dayNum != null) {
                            summary.day_number = Convert.ToInt32(dayNum);
                            summary.date = DateTime.Now.ToString("yyyy-MM-dd");
                        }
                    }
                }

                // Balance
                if (hospital.m_state.m_budget != null) {
                    object bal = ReflectionHelper.GetFieldValue(hospital.m_state.m_budget, "m_currentBalance");
                    summary.hospital_balance = (bal != null) ? Convert.ToInt64(bal) : 0;
                }

                // Departamentos
                summary.departments = new List<DepartmentDailySummary>();
                summary.overall = new OverallDailyStats();
                summary.overall.recommendations = new List<string>();

                IList depts = hospital.m_departments as IList;
                if (depts != null && depts.Count > 0) {
                    foreach (object deptObj in depts) {
                        if (deptObj == null) continue;
                        
                        object pData = ReflectionHelper.GetFieldValue(deptObj, "m_departmentPersistentData");
                        if (pData == null) continue;

                        DepartmentDailySummary d = new DepartmentDailySummary();
                        
                        // Nombre
                        try {
                            object deptTypePointer = ReflectionHelper.GetFieldValue(pData, "m_departmentType");
                            if (deptTypePointer != null) {
                                object idObj = ReflectionHelper.GetFieldValue(deptTypePointer, "m_id");
                                if (idObj != null) {
                                    d.name = StringTable.GetInstance().GetLocalizedText(idObj.ToString());
                                }
                            }
                        } catch { d.name = "Unknown"; }

                        // Personal (v1.9.5 - Separar clinico vs administrativo, igual que CaptureState)
                        int dDay = 0;
                        int dNight = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_doctors", ref dDay, ref dNight);
                        ReflectionHelper.CountStaffByShift(pData, "m_nurses", ref dDay, ref dNight);
                        ReflectionHelper.CountStaffByShift(pData, "m_labSpecialists", ref dDay, ref dNight);
                        // Administrativos por separado (NO se mezclan con clínico)
                        int adminD = 0, adminN = 0;
                        ReflectionHelper.CountStaffByShift(pData, "m_civilianEmployees", ref adminD, ref adminN);
                        d.staff_day = dDay;
                        d.staff_night = dNight;
                        d.staff_total = dDay + dNight + adminD + adminN;

                        // DailyStatistics completo
                        object stats = ReflectionHelper.GetFieldValue(pData, "m_todaysStatistics");
                        if (stats != null) {
                            try {
                                // Pacientes
                                object treatedObj = ReflectionHelper.GetFieldValue(stats, "m_treatedPatients");
                                d.treated_patients = (treatedObj != null) ? Convert.ToInt32(treatedObj) : 0;

                                object untreatedObj = ReflectionHelper.GetFieldValue(stats, "m_untreatedPatients");
                                d.untreated_patients = (untreatedObj != null) ? Convert.ToInt32(untreatedObj) : 0;

                                object deadObj = ReflectionHelper.GetFieldValue(stats, "m_deadPatients");
                                d.dead_patients = (deadObj != null) ? Convert.ToInt32(deadObj) : 0;

                                object wrongObj = ReflectionHelper.GetFieldValue(stats, "m_incorrectlyDiagnosedPatients");
                                d.wrongly_diagnosed = (wrongObj != null) ? Convert.ToInt32(wrongObj) : 0;

                                object percObj = ReflectionHelper.GetFieldValue(stats, "m_treatedPercentage");
                                d.treated_percentage = (percObj != null) ? (float)Convert.ToDouble(percObj) : 0f;

                                // Ingresos
                                object incClinicObj = ReflectionHelper.GetFieldValue(stats, "m_incomeClinic");
                                d.income_clinic = (incClinicObj != null) ? Convert.ToInt64(incClinicObj) : 0;

                                object incHospObj = ReflectionHelper.GetFieldValue(stats, "m_incomeHospitalization");
                                d.income_hospitalization = (incHospObj != null) ? Convert.ToInt64(incHospObj) : 0;

                                object incFoodObj = ReflectionHelper.GetFieldValue(stats, "m_incomeFood");
                                d.income_food = (incFoodObj != null) ? Convert.ToInt64(incFoodObj) : 0;
                                d.income_total = d.income_clinic + d.income_hospitalization + d.income_food;

                                // Gastos
                                object wageClinicObj = ReflectionHelper.GetFieldValue(stats, "m_wagesClinic");
                                d.wages_clinic = (wageClinicObj != null) ? Convert.ToInt64(wageClinicObj) : 0;

                                object wageHospObj = ReflectionHelper.GetFieldValue(stats, "m_wagesHospitalization");
                                d.wages_hospitalization = (wageHospObj != null) ? Convert.ToInt64(wageHospObj) : 0;

                                object expBuildObj = ReflectionHelper.GetFieldValue(stats, "m_expensesBuilding");
                                d.expenses_building = (expBuildObj != null) ? Convert.ToInt64(expBuildObj) : 0;

                                object expAmbObj = ReflectionHelper.GetFieldValue(stats, "m_expensesAmbulance");
                                d.expenses_ambulance = (expAmbObj != null) ? Convert.ToInt64(expAmbObj) : 0;
                                d.expenses_total = d.wages_clinic + d.wages_hospitalization + d.expenses_building + d.expenses_ambulance;

                                // Resultado
                                object profitObj = ReflectionHelper.GetFieldValue(stats, "m_profit");
                                d.profit = (profitObj != null) ? Convert.ToInt64(profitObj) : 0;

                                // Satisfacción
                                object satPatObj = ReflectionHelper.GetFieldValue(stats, "m_averageSatisfactionPatients");
                                if (satPatObj != null) {
                                    float satPatValue = (float)Convert.ToDouble(satPatObj);
                                    d.satisfaction_patients = float.IsNaN(satPatValue) ? 0.0f : satPatValue;
                                } else {
                                    d.satisfaction_patients = 0.0f;
                                }

                                object satStaffObj = ReflectionHelper.GetFieldValue(stats, "m_averageSatisfactionStaff");
                                if (satStaffObj != null) {
                                    float satStaffValue = (float)Convert.ToDouble(satStaffObj);
                                    d.satisfaction_staff = float.IsNaN(satStaffValue) ? 0.0f : satStaffValue;
                                } else {
                                    d.satisfaction_staff = 0.0f;
                                }

                                object repObj = ReflectionHelper.GetFieldValue(stats, "m_reputation");
                                d.reputation = (repObj != null) ? (float)Convert.ToDouble(repObj) : 0.5f;

                            } catch (Exception ex) {
                                if (Plugin.Log != null) Plugin.Log.LogError("DailySummary stats extraction error: " + ex.Message);
                            }
                        }

                        // Calcular métricas derivadas
                        int totalPatients = d.treated_patients + d.untreated_patients;
                        d.avg_wait_time = 0f;
                        d.avg_ratio = (d.staff_total > 0) ? (float)totalPatients / d.staff_total : (float)totalPatients;
                        
                        // Determinar salud del departamento
                        if (d.dead_patients > 0 || d.satisfaction_patients < 0.4f) {
                            d.health_status = "CRITICAL";
                        } else if (d.untreated_patients > 0 || d.avg_ratio > 3.0f) {
                            d.health_status = "WARNING";
                        } else if (d.satisfaction_patients > 0.7f && d.avg_ratio < 1.5f) {
                            d.health_status = "EXCELLENT";
                        } else {
                            d.health_status = "GOOD";
                        }

                        // Per-room end-of-day statistics (notas tareas.txt)
                        d.rooms = new List<RoomDailySummary>();
                        try {
                            IList rooms = ReflectionHelper.GetFieldValue(pData, "m_rooms") as IList;
                            if (rooms == null) rooms = ReflectionHelper.GetFieldValue(deptObj, "m_rooms") as IList;
                            if (rooms != null) {
                                foreach (object roomObj in rooms) {
                                    if (roomObj == null) continue;
                                    RoomDailySummary room = new RoomDailySummary();
                                    object rNameObj = ReflectionHelper.GetFieldValue(roomObj, "m_name");
                                    if (rNameObj == null) rNameObj = ReflectionHelper.GetFieldValue(roomObj, "m_id");
                                    room.name = (rNameObj != null) ? rNameObj.ToString() : "Room";

                                    object rStats = ReflectionHelper.GetFieldValue(roomObj, "m_todaysStatistics");
                                    if (rStats != null) {
                                        object rTreated = ReflectionHelper.GetFieldValue(rStats, "m_treatedPatients");
                                        object rDead    = ReflectionHelper.GetFieldValue(rStats, "m_deadPatients");
                                        object rSat     = ReflectionHelper.GetFieldValue(rStats, "m_averageSatisfactionPatients");
                                        room.patients_treated = (rTreated != null) ? Convert.ToInt32(rTreated) : 0;
                                        room.patients_dead    = (rDead    != null) ? Convert.ToInt32(rDead)    : 0;
                                        if (rSat != null) {
                                            float satVal = (float)Convert.ToDouble(rSat);
                                            room.satisfaction = float.IsNaN(satVal) ? 0f : satVal;
                                        }
                                    }
                                    room.status = (room.patients_dead > 0) ? "CRITICAL"
                                                : (room.satisfaction < 0.4f && room.patients_treated > 0) ? "WARNING"
                                                : "OK";
                                    d.rooms.Add(room);
                                }
                            }
                        } catch (Exception ex) {
                            if (Plugin.Log != null) Plugin.Log.LogWarning("Room stats error: " + ex.Message);
                        }

                        summary.departments.Add(d);

                        // Acumular en overall
                        summary.overall.total_income += d.income_total;
                        summary.overall.total_wages += d.wages_clinic + d.wages_hospitalization;
                        summary.overall.total_expenses += d.expenses_total;
                        summary.overall.total_patients_treated += d.treated_patients;
                        summary.overall.total_patients_abandoned += d.untreated_patients;
                        summary.overall.total_deaths += d.dead_patients;
                    }
                }

                // expenses_total already includes wages_clinic + wages_hospitalization,
                // so subtracting wages again would double-count them.
                summary.overall.daily_profit = summary.overall.total_income - summary.overall.total_expenses;
                return summary;

            } catch (Exception e) {
                if (Plugin.Log != null) Plugin.Log.LogError("CaptureDailySummary Error: " + e.Message);
                return null;
            }
        }
    }
}
