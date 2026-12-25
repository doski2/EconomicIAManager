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
        // ─── Shared helpers ───────────────────────────────────────────────────

        private static string GetDepartmentName(object pData)
        {
            try {
                object deptTypePointer = ReflectionHelper.GetFieldValue(pData, "m_departmentType");
                if (deptTypePointer != null) {
                    object idObj = ReflectionHelper.GetFieldValue(deptTypePointer, "m_id");
                    if (idObj != null)
                        return StringTable.GetInstance().GetLocalizedText(idObj.ToString());
                }
            } catch { }
            return "Unknown";
        }

        private struct StaffCounts
        {
            public int doctorsDay, doctorsNight;
            public int nursesDay, nursesNight;
            public int labDay, labNight;
            public int adminDay, adminNight;
            public int clinicalDay, clinicalNight, clinicalTotal;
            public int adminTotal, total;
        }

        private static StaffCounts CountAllStaff(object pData)
        {
            StaffCounts s = new StaffCounts();
            ReflectionHelper.CountStaffByShift(pData, "m_doctors",        ref s.doctorsDay,  ref s.doctorsNight);
            ReflectionHelper.CountStaffByShift(pData, "m_nurses",         ref s.nursesDay,   ref s.nursesNight);
            ReflectionHelper.CountStaffByShift(pData, "m_labSpecialists", ref s.labDay,      ref s.labNight);
            ReflectionHelper.CountStaffByShift(pData, "m_civilianEmployees", ref s.adminDay, ref s.adminNight);
            s.clinicalDay   = s.doctorsDay  + s.nursesDay  + s.labDay;
            s.clinicalNight = s.doctorsNight + s.nursesNight + s.labNight;
            s.clinicalTotal = s.clinicalDay + s.clinicalNight;
            s.adminTotal    = s.adminDay + s.adminNight;
            s.total         = s.clinicalTotal + s.adminTotal;
            return s;
        }

        private static string DetermineHealthStatus(int treated, int dead, float satisfaction,
                                                    int untreated, float ratio)
        {
            if (dead > 0) return "CRITICAL";
            if (treated > 0 && satisfaction < AnalysisThresholds.SatisfactionLow) return "CRITICAL";
            if (untreated > 0 || ratio > AnalysisThresholds.RatioCritical) return "WARNING";
            if (treated > 0 && satisfaction > AnalysisThresholds.SatisfactionHigh
                && ratio < 1.5f) return "EXCELLENT";
            return "GOOD";
        }

        private static List<RoomDailySummary> CaptureDepartmentRooms(object deptObj, object pData)
        {
            List<RoomDailySummary> rooms = new List<RoomDailySummary>();
            try {
                IList roomList = ReflectionHelper.GetFieldValue(pData, "m_rooms") as IList;
                if (roomList == null) roomList = ReflectionHelper.GetFieldValue(deptObj, "m_rooms") as IList;
                if (roomList == null) return rooms;

                foreach (object roomObj in roomList) {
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
                                : (room.satisfaction < AnalysisThresholds.SatisfactionLow
                                   && room.patients_treated > 0) ? "WARNING"
                                : "OK";
                    rooms.Add(room);
                }
            } catch (Exception ex) {
                if (Plugin.Log != null) Plugin.Log.LogWarning("Room stats error: " + ex.Message);
            }
            return rooms;
        }

        /// <summary>
        /// Capture room stats for all departments (called each tick; used on day change).
        /// </summary>
        public static Dictionary<string, List<RoomDailySummary>> CaptureAllDepartmentRooms()
        {
            Dictionary<string, List<RoomDailySummary>> result =
                new Dictionary<string, List<RoomDailySummary>>();
            try {
                Hospital hospital = Hospital.Instance;
                if (hospital == null) return result;
                IList depts = hospital.m_departments as IList;
                if (depts == null) return result;

                foreach (object deptObj in depts) {
                    if (deptObj == null) continue;
                    object pData = ReflectionHelper.GetFieldValue(deptObj, "m_departmentPersistentData");
                    if (pData == null) continue;
                    string name = GetDepartmentName(pData);
                    result[name] = CaptureDepartmentRooms(deptObj, pData);
                }
            } catch (Exception ex) {
                if (Plugin.Log != null) Plugin.Log.LogWarning("CaptureAllDepartmentRooms: " + ex.Message);
            }
            return result;
        }

        /// <summary>
        /// Build end-of-day summary from the last snapshot of the completed day.
        /// Avoids reading game state after the day has already rolled over.
        /// </summary>
        public static HospitalDailySummary BuildDailySummaryFromSnapshot(
            HospitalSnapshot snap, int dayNumber,
            Dictionary<string, List<RoomDailySummary>> roomsByDept)
        {
            if (snap == null) return null;

            HospitalDailySummary summary = new HospitalDailySummary();
            summary.day_number = dayNumber;
            summary.date = string.Format("Day-{0}", dayNumber);
            summary.hospital_balance = snap.hospital_balance;
            summary.departments = new List<DepartmentDailySummary>();
            summary.overall = new OverallDailyStats();

            foreach (DepartmentData src in snap.departments) {
                DepartmentDailySummary d = new DepartmentDailySummary();
                d.name               = src.name;
                d.staff_day          = src.staff_day;
                d.staff_night        = src.staff_night;
                d.staff_total        = src.staff;
                d.treated_patients   = src.treated_today;
                d.untreated_patients = src.untreated_today;
                d.dead_patients      = src.dead_today;
                d.income_total       = src.income_today;
                d.wages_clinic       = src.wages_today;
                d.satisfaction_patients = src.satisfaction_today;
                d.avg_wait_time      = src.avg_wait_time;
                d.avg_ratio          = src.ratio;
                d.health_status      = DetermineHealthStatus(
                    d.treated_patients, d.dead_patients, d.satisfaction_patients,
                    d.untreated_patients, d.avg_ratio);

                if (roomsByDept != null) {
                    List<RoomDailySummary> rooms;
                    if (roomsByDept.TryGetValue(src.name, out rooms))
                        d.rooms = rooms;
                    else
                        d.rooms = new List<RoomDailySummary>();
                } else {
                    d.rooms = new List<RoomDailySummary>();
                }

                summary.departments.Add(d);
                summary.overall.total_income              += d.income_total;
                summary.overall.total_wages               += d.wages_clinic;
                summary.overall.total_patients_treated    += d.treated_patients;
                summary.overall.total_patients_abandoned += d.untreated_patients;
                summary.overall.total_deaths              += d.dead_patients;
            }

            summary.overall.total_expenses = summary.overall.total_wages;
            summary.overall.daily_profit = summary.overall.total_income - summary.overall.total_expenses;
            return summary;
        }

        // ─── Live snapshot ────────────────────────────────────────────────────

        public static HospitalSnapshot CaptureState(float abandonThreshold)
        {
            try {
                Hospital hospital = Hospital.Instance;
                if (hospital == null || hospital.m_state == null) return null;

                HospitalSnapshot snap = new HospitalSnapshot();

                if (hospital.m_state.m_budget != null) {
                    object bal = ReflectionHelper.GetFieldValue(hospital.m_state.m_budget, "m_currentBalance");
                    snap.hospital_balance = (bal != null) ? Convert.ToInt64(bal) : 0;
                }

                object hospStatus = ReflectionHelper.GetFieldValue(hospital, "m_currentHospitalStatus");
                if (hospStatus != null) {
                    object pharmObj = ReflectionHelper.GetFieldValue(hospStatus, "m_patientsWaitingForPharmacy");
                    snap.pharmacy_waiting = (pharmObj != null) ? Convert.ToInt32(pharmObj) : 0;
                }

                DayTime dt = DayTime.Instance;
                if (dt != null) {
                    object timeObj = ReflectionHelper.GetFieldValue(dt, "m_persistentData");
                    if (timeObj != null) {
                        object rawHours = ReflectionHelper.GetFieldValue(timeObj, "m_currentTimeHours");
                        if (rawHours != null) {
                            double totalHours = Convert.ToDouble(rawHours);
                            int h = (int)Math.Floor(totalHours) % 24;
                            int m = (int)Math.Floor((totalHours - Math.Floor(totalHours)) * 60);
                            snap.game_time    = string.Format("{0:00}:{1:00}", h, m);
                            snap.precise_hour = (float)totalHours;
                        }
                        object dayNum = ReflectionHelper.GetFieldValue(timeObj, "m_day");
                        if (dayNum != null) snap.day_number = Convert.ToInt32(dayNum);
                    }
                }

                snap.departments = new List<DepartmentData>();
                IList depts = hospital.m_departments as IList;

                if (depts != null && depts.Count > 0) {
                    foreach (object deptObj in depts) {
                        if (deptObj == null) continue;
                        object pData = ReflectionHelper.GetFieldValue(deptObj, "m_departmentPersistentData");
                        if (pData == null) continue;

                        DepartmentData d = new DepartmentData();
                        d.name = GetDepartmentName(pData);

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
                                    if (waitValue > 0f) {
                                        // El juego guarda segundos; se usa su propia conversión a horas de juego
                                        float waitInHours = (dt != null)
                                            ? dt.RealTimeSecondsToIngameTimeHours(waitValue)
                                            : waitValue * 24f / 3600f;
                                        totalWaitTime += waitInHours;
                                        waitingPatients++;
                                        if (waitInHours > d.max_wait_time) {
                                            d.max_wait_time = waitInHours;
                                            object nameObj = ReflectionHelper.GetFieldValue(entity, "m_name");
                                            if (nameObj == null) nameObj = ReflectionHelper.GetFieldValue(entity, "m_entityId");
                                            d.critical_patient_id = (nameObj != null)
                                                ? nameObj.ToString()
                                                : "PAT_" + entity.GetHashCode();
                                        }
                                    }
                                }
                            }
                        }

                        d.waiting_patients = waitingPatients;
                        d.avg_wait_time = (waitingPatients > 0) ? (totalWaitTime / waitingPatients) : 0f;

                        d.income_today = 0;
                        d.wages_today = 0;
                        d.treated_today = 0;
                        d.untreated_today = 0;
                        d.dead_today = 0;
                        d.satisfaction_today = 0.5f;

                        object stats = ReflectionHelper.GetFieldValue(pData, "m_todaysStatistics");
                        if (stats != null) {
                            try {
                                object incClinicObj = ReflectionHelper.GetFieldValue(stats, "m_incomeClinic");
                                object incHospObj   = ReflectionHelper.GetFieldValue(stats, "m_incomeHospitalization");
                                d.income_today = (incClinicObj != null ? Convert.ToInt64(incClinicObj) : 0L)
                                              + (incHospObj   != null ? Convert.ToInt64(incHospObj)   : 0L);

                                object wageClinicObj = ReflectionHelper.GetFieldValue(stats, "m_wagesClinic");
                                object wageHospObj   = ReflectionHelper.GetFieldValue(stats, "m_wagesHospitalization");
                                d.wages_today = (wageClinicObj != null ? Convert.ToInt64(wageClinicObj) : 0L)
                                             + (wageHospObj   != null ? Convert.ToInt64(wageHospObj)   : 0L);

                                object treatedObj = ReflectionHelper.GetFieldValue(stats, "m_treatedPatients");
                                if (treatedObj != null) d.treated_today = Convert.ToInt32(treatedObj);

                                object untreatedObj = ReflectionHelper.GetFieldValue(stats, "m_untreatedPatients");
                                if (untreatedObj != null) d.untreated_today = Convert.ToInt32(untreatedObj);

                                object deadObj = ReflectionHelper.GetFieldValue(stats, "m_deadPatients");
                                if (deadObj != null) d.dead_today = Convert.ToInt32(deadObj);

                                object satObj = ReflectionHelper.GetFieldValue(stats, "m_averageSatisfactionPatients");
                                if (satObj != null) {
                                    float satValue = (float)Convert.ToDouble(satObj);
                                    d.satisfaction_today = float.IsNaN(satValue) ? 0.0f : satValue;
                                }
                            } catch (Exception ex) {
                                if (Plugin.Log != null) Plugin.Log.LogError("Stats extraction error: " + ex.Message);
                            }
                        }

                        StaffCounts staff = CountAllStaff(pData);
                        d.doctors_day = staff.doctorsDay;   d.doctors_night = staff.doctorsNight;
                        d.nurses_day  = staff.nursesDay;    d.nurses_night  = staff.nursesNight;
                        d.lab_specialists_day  = staff.labDay;   d.lab_specialists_night  = staff.labNight;
                        d.admin_day   = staff.adminDay;     d.admin_night   = staff.adminNight;
                        d.staff_day   = staff.clinicalDay;  d.staff_night   = staff.clinicalNight;
                        d.clinical_staff        = staff.clinicalTotal;
                        d.administrative_staff  = staff.adminTotal;
                        d.staff                 = staff.total;

                        d.ratio = (d.clinical_staff > 0)
                            ? (float)d.patients / d.clinical_staff
                            : (float)d.patients;

                        if (d.max_wait_time > abandonThreshold)
                            d.status = "CRITICAL_WAIT";
                        else if (d.ratio > AnalysisThresholds.RatioHigh)
                            d.status = "OVERLOADED";
                        else
                            d.status = "OK";

                        snap.departments.Add(d);
                    }
                }
                return snap;
            } catch (Exception e) {
                if (Plugin.Log != null) Plugin.Log.LogError("CaptureState Error: " + e.Message);
                return null;
            }
        }

        // ─── Full daily summary (live game read — used only as fallback) ──────

        public static HospitalDailySummary CaptureDailySummary()
        {
            try {
                Hospital hospital = Hospital.Instance;
                if (hospital == null || hospital.m_state == null) return null;

                HospitalDailySummary summary = new HospitalDailySummary();

                DayTime dt = DayTime.Instance;
                if (dt != null) {
                    object dayObj = ReflectionHelper.GetFieldValue(dt, "m_persistentData");
                    if (dayObj != null) {
                        object dayNum = ReflectionHelper.GetFieldValue(dayObj, "m_day");
                        if (dayNum != null) {
                            summary.day_number = Convert.ToInt32(dayNum);
                            summary.date = string.Format("Day-{0}", summary.day_number);
                        }
                    }
                }

                if (hospital.m_state.m_budget != null) {
                    object bal = ReflectionHelper.GetFieldValue(hospital.m_state.m_budget, "m_currentBalance");
                    summary.hospital_balance = (bal != null) ? Convert.ToInt64(bal) : 0;
                }

                summary.departments = new List<DepartmentDailySummary>();
                summary.overall = new OverallDailyStats();

                IList depts = hospital.m_departments as IList;
                if (depts != null && depts.Count > 0) {
                    foreach (object deptObj in depts) {
                        if (deptObj == null) continue;
                        object pData = ReflectionHelper.GetFieldValue(deptObj, "m_departmentPersistentData");
                        if (pData == null) continue;

                        DepartmentDailySummary d = new DepartmentDailySummary();
                        d.name = GetDepartmentName(pData);

                        StaffCounts staff = CountAllStaff(pData);
                        d.staff_day   = staff.clinicalDay;
                        d.staff_night = staff.clinicalNight;
                        d.staff_total = staff.total;

                        object stats = ReflectionHelper.GetFieldValue(pData, "m_todaysStatistics");
                        if (stats != null) {
                            try {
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

                                object incClinicObj = ReflectionHelper.GetFieldValue(stats, "m_incomeClinic");
                                d.income_clinic = (incClinicObj != null) ? Convert.ToInt64(incClinicObj) : 0;

                                object incHospObj = ReflectionHelper.GetFieldValue(stats, "m_incomeHospitalization");
                                d.income_hospitalization = (incHospObj != null) ? Convert.ToInt64(incHospObj) : 0;

                                object incFoodObj = ReflectionHelper.GetFieldValue(stats, "m_incomeFood");
                                d.income_food = (incFoodObj != null) ? Convert.ToInt64(incFoodObj) : 0;
                                d.income_total = d.income_clinic + d.income_hospitalization + d.income_food;

                                object wageClinicObj = ReflectionHelper.GetFieldValue(stats, "m_wagesClinic");
                                d.wages_clinic = (wageClinicObj != null) ? Convert.ToInt64(wageClinicObj) : 0;

                                object wageHospObj = ReflectionHelper.GetFieldValue(stats, "m_wagesHospitalization");
                                d.wages_hospitalization = (wageHospObj != null) ? Convert.ToInt64(wageHospObj) : 0;

                                object expBuildObj = ReflectionHelper.GetFieldValue(stats, "m_expensesBuilding");
                                d.expenses_building = (expBuildObj != null) ? Convert.ToInt64(expBuildObj) : 0;

                                object expAmbObj = ReflectionHelper.GetFieldValue(stats, "m_expensesAmbulance");
                                d.expenses_ambulance = (expAmbObj != null) ? Convert.ToInt64(expAmbObj) : 0;
                                d.expenses_total = d.wages_clinic + d.wages_hospitalization
                                                 + d.expenses_building + d.expenses_ambulance;

                                object profitObj = ReflectionHelper.GetFieldValue(stats, "m_profit");
                                d.profit = (profitObj != null) ? Convert.ToInt64(profitObj) : 0;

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

                        int clinicalStaff = staff.clinicalTotal;
                        d.avg_wait_time = 0f;
                        d.avg_ratio = (clinicalStaff > 0)
                            ? (float)(d.treated_patients + d.untreated_patients) / clinicalStaff
                            : (float)(d.treated_patients + d.untreated_patients);

                        d.health_status = DetermineHealthStatus(
                            d.treated_patients, d.dead_patients, d.satisfaction_patients,
                            d.untreated_patients, d.avg_ratio);

                        d.rooms = CaptureDepartmentRooms(deptObj, pData);
                        summary.departments.Add(d);

                        summary.overall.total_income              += d.income_total;
                        summary.overall.total_wages               += d.wages_clinic + d.wages_hospitalization;
                        summary.overall.total_expenses            += d.expenses_total;
                        summary.overall.total_patients_treated    += d.treated_patients;
                        summary.overall.total_patients_abandoned  += d.untreated_patients;
                        summary.overall.total_deaths              += d.dead_patients;
                    }
                }

                summary.overall.daily_profit = summary.overall.total_income - summary.overall.total_expenses;
                return summary;

            } catch (Exception e) {
                if (Plugin.Log != null) Plugin.Log.LogError("CaptureDailySummary Error: " + e.Message);
                return null;
            }
        }
    }
}
