using System.Collections.Generic;

namespace EconomicIAManager.Models
{
    public class HospitalSnapshot
    {
        public long hospital_balance { get; set; }
        public string game_time { get; set; }
        public float precise_hour { get; set; }
        public int day_number { get; set; }
        public int pharmacy_waiting { get; set; }  // v1.9.6: pacientes esperando en farmacia
        public List<int> load_history { get; set; }
        public List<DepartmentData> departments { get; set; }

        public HospitalSnapshot() {
            load_history = new List<int>();
            departments = new List<DepartmentData>();
        }
    }

    public class DepartmentData
    {
        public string name { get; set; }
        public int staff { get; set; }
        public int staff_day { get; set; }
        public int staff_night { get; set; }
        public int clinical_staff { get; set; }
        public int administrative_staff { get; set; }
        
        // Desglose por tipo (v1.9.5)
        public int doctors_day { get; set; }
        public int doctors_night { get; set; }
        public int nurses_day { get; set; }
        public int nurses_night { get; set; }
        public int lab_specialists_day { get; set; }
        public int lab_specialists_night { get; set; }
        public int admin_day { get; set; }
        public int admin_night { get; set; }
        
        public int patients { get; set; }
        public float ratio { get; set; }
        public string status { get; set; }
        
        // Alerta de Abandono (v1.7.0-1.9.3)
        public float max_wait_time { get; set; }
        public float avg_wait_time { get; set; }
        public int waiting_patients { get; set; }
        public string critical_patient_id { get; set; }

        // Estadísticas Diarias (v1.8.0-1.9.3)
        public long income_today { get; set; }
        public long wages_today { get; set; }
        public int treated_today { get; set; }
        public int untreated_today { get; set; }
        public int dead_today { get; set; }
        public float satisfaction_today { get; set; }
    }
}
