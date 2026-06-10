using System;
using System.Collections.Generic;

namespace EconomicIAManager.Models
{
    /// <summary>
    /// Resumen completo del hospital al fin de cada día (v1.9.0)
    /// Usado para análisis históricos e IA de recomendaciones
    /// </summary>
    public class HospitalDailySummary
    {
        public string date { get; set; }
        public int day_number { get; set; }
        public long hospital_balance { get; set; }
        public List<DepartmentDailySummary> departments { get; set; }
        public OverallDailyStats overall { get; set; }
    }

    /// <summary>
    /// Estadísticas de una sala individual al fin del día (notas tareas.txt)
    /// </summary>
    public class RoomDailySummary
    {
        public string name { get; set; }
        public int patients_treated { get; set; }
        public int patients_dead { get; set; }
        public float avg_wait_time { get; set; }
        public float satisfaction { get; set; }
        public string status { get; set; } // "OK", "WARNING", "CRITICAL"
    }

    /// <summary>
    /// Resumen diario por departamento
    /// Capturado del DailyStatistics del juego
    /// </summary>
    public class DepartmentDailySummary
    {
        public string name { get; set; }
        public int staff_day { get; set; }
        public int staff_night { get; set; }
        public int staff_total { get; set; }
        public List<RoomDailySummary> rooms { get; set; }

        // Resultados de pacientes
        public int treated_patients { get; set; }
        public int untreated_patients { get; set; }
        public int dead_patients { get; set; }
        public int wrongly_diagnosed { get; set; }
        public float treated_percentage { get; set; }

        // Ingresos
        public long income_clinic { get; set; }
        public long income_hospitalization { get; set; }
        public long income_food { get; set; }
        public long income_total { get; set; }

        // Gastos
        public long wages_clinic { get; set; }
        public long wages_hospitalization { get; set; }
        public long expenses_building { get; set; }
        public long expenses_ambulance { get; set; }
        public long expenses_total { get; set; }

        // Resultado final
        public long profit { get; set; }

        // Satisfacción
        public float satisfaction_patients { get; set; }
        public float satisfaction_staff { get; set; }
        public float reputation { get; set; }

        // Calculados por IA
        public float avg_wait_time { get; set; }
        public float avg_ratio { get; set; }
        public string health_status { get; set; } // "EXCELLENT", "GOOD", "WARNING", "CRITICAL"
    }

    /// <summary>
    /// Estadísticas generales del hospital para el día
    /// </summary>
    public class OverallDailyStats
    {
        public long total_income { get; set; }
        public long total_wages { get; set; }
        public long total_expenses { get; set; }
        public long daily_profit { get; set; }
        public int total_patients_treated { get; set; }
        public int total_patients_abandoned { get; set; }
        public int total_deaths { get; set; }
        public float reputation_change { get; set; }
        public List<string> recommendations { get; set; } // Sugerencias de IA
    }
}
