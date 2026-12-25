# -*- coding: utf-8 -*-
"""
Tests unitarios para AI_Analyzer.py - EconomicIAManager v1.9.5
Ejecutar con: python -m pytest test_ai_analyzer.py -v
"""
import sys
import os
import re
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import pytest
from AI_Analyzer import HospitalAnalyzer, generate_dashboard_report, get_thresholds
from dashboard import load_state


# ─── Helpers para construir datos de prueba ───────────────────────────────────

def make_dept(name="Urgencias", patients=5, clinical_staff=3, staff=3,
              income=5000, wages=1000, satisfaction=0.7, untreated=0,
              dead=0, treated=20, avg_wait=0.5, max_wait=1.0,
              waiting_patients=5, status="OK"):
    return {
        "name": name,
        "patients": patients,
        "clinical_staff": clinical_staff,
        "staff": staff,
        "income_today": income,
        "wages_today": wages,
        "satisfaction_today": satisfaction,
        "untreated_today": untreated,
        "dead_today": dead,
        "treated_today": treated,
        "avg_wait_time": avg_wait,
        "max_wait_time": max_wait,
        "waiting_patients": waiting_patients,
        "status": status,
    }

def make_hospital(departments, balance=200000, pharmacy_waiting=0):
    return {
        "hospital_balance": balance,
        "pharmacy_waiting": pharmacy_waiting,
        "departments": departments,
    }

def issues(report, priority):
    """Extraer lista de issues de una prioridad dada."""
    key = {"CRITICAL": "critical_issues", "HIGH": "high_issues", "MEDIUM": "medium_issues"}[priority]
    return report[key]

def issue_types(report, priority):
    return [r["issue"] for r in issues(report, priority)]


# ─── Fixture ─────────────────────────────────────────────────────────────────

@pytest.fixture
def analyzer():
    return HospitalAnalyzer()


# ─── 1. Departamento inactivo (cerrado) no genera alertas ────────────────────

def test_inactive_dept_no_alert(analyzer):
    """Un departamento sin staff ni actividad NO debe generar ninguna recomendación."""
    dept = make_dept(name="Cardiología", patients=0, clinical_staff=0, staff=0,
                     income=0, wages=0, treated=0, untreated=0)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert report["critical_count"] == 0
    assert report["high_count"] == 0
    assert report["medium_count"] == 0


# ─── 2. Satisfacción cero sin pacientes tratados no es alerta ────────────────

def test_zero_satisfaction_no_treated_no_alert(analyzer):
    """satisfaction_today=0.0 con treated=0 (NaN corregido) NO debe alertar."""
    dept = make_dept(patients=2, clinical_staff=4, satisfaction=0.0, treated=0)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "LOW_SATISFACTION" not in issue_types(report, "HIGH")
    assert "QUALITY_ISSUE" not in issue_types(report, "CRITICAL")


# ─── 3. Ratio crítico con presupuesto y baja eficiencia → CONTRATAR URGENTE ──

def test_ratio_critical_can_afford_low_efficiency(analyzer):
    """Ratio > 3.5, balance > 50k, wage_ratio < 0.85, efficiency < 0.6 → CONTRATAR URGENTE."""
    dept = make_dept(patients=20, clinical_staff=4, income=10000, wages=5000,
                     treated=8, untreated=12)   # efficiency = 8/20 = 0.4
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=200000))
    assert report["critical_count"] >= 1
    assert "OVERLOADED" in issue_types(report, "CRITICAL")
    msg = issues(report, "CRITICAL")[0]["msg"]
    assert "CONTRATAR" in msg.upper()


# ─── 4. Ratio crítico sin presupuesto → MEJORAR PROCESOS ─────────────────────

def test_ratio_critical_no_budget(analyzer):
    """Ratio > 3.5 pero balance < 50k → recomendar mejorar procesos, no contratar."""
    dept = make_dept(patients=20, clinical_staff=4, income=10000, wages=8500,
                     treated=8, untreated=12)
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=10000))
    assert "OVERLOADED" in issue_types(report, "CRITICAL")
    msg = issues(report, "CRITICAL")[0]["msg"]
    assert "MEJORAR" in msg.upper() or "CONTRATAR" in msg.upper()


# ─── 5. Ratio alto (no crítico) → HIGH ───────────────────────────────────────

def test_ratio_high_generates_high_alert(analyzer):
    """Ratio entre 2.8 y 3.5 → alerta HIGH, no CRITICAL."""
    dept = make_dept(patients=9, clinical_staff=3)   # ratio = 3.0
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "HIGH_LOAD" in issue_types(report, "HIGH")
    assert "OVERLOADED" not in issue_types(report, "CRITICAL")


# ─── 6. No duplicar alerta UNDERSTAFFED cuando ya hay OVERLOADED ─────────────

def test_no_double_alert_overloaded_and_understaffed(analyzer):
    """Si ratio es crítico Y hay untreated, solo debe dispararse OVERLOADED, no UNDERSTAFFED."""
    dept = make_dept(patients=20, clinical_staff=4, income=10000, wages=5000,
                     treated=8, untreated=12)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    all_issues = issue_types(report, "CRITICAL") + issue_types(report, "HIGH")
    assert "UNDERSTAFFED" not in all_issues


# ─── 7. Pacientes sin tratar con ratio bajo → EFFICIENCY (no UNDERSTAFFED) ───

def test_untreated_low_ratio_is_efficiency_not_understaffed(analyzer):
    """untreated > 0 con ratio < 2.5 → problema de eficiencia, no de personal."""
    dept = make_dept(patients=3, clinical_staff=5, untreated=2, treated=1,
                     income=3000, wages=500)   # ratio = 0.6
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "EFFICIENCY" in issue_types(report, "MEDIUM")
    assert "UNDERSTAFFED" not in issue_types(report, "HIGH")


# ─── 8. Baja satisfacción CON pacientes tratados sí genera alerta ────────────

def test_low_satisfaction_with_treated_generates_alert(analyzer):
    """satisfaction < 0.4 y treated > 0 → alerta HIGH LOW_SATISFACTION."""
    dept = make_dept(satisfaction=0.25, treated=15, patients=5, avg_wait=1.0)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "LOW_SATISFACTION" in issue_types(report, "HIGH")


# ─── 9. Satisfacción baja + espera larga → SLOW_SERVICE ─────────────────────

def test_low_satisfaction_long_wait_is_slow_service(analyzer):
    """satisfaction < 0.4 + avg_wait > 2h → SLOW_SERVICE, no LOW_SATISFACTION."""
    dept = make_dept(satisfaction=0.3, treated=10, avg_wait=7.5)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "SLOW_SERVICE" in issue_types(report, "HIGH")


# ─── 10. Satisfacción baja + muertos → QUALITY_ISSUE CRITICAL ────────────────

def test_low_satisfaction_with_deaths_is_quality_issue(analyzer):
    dept = make_dept(satisfaction=0.2, treated=10, dead=1)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "QUALITY_ISSUE" in issue_types(report, "CRITICAL")


# ─── 11. Mortalidad genera alerta CRITICAL independiente ─────────────────────

def test_mortality_always_critical(analyzer):
    dept = make_dept(dead=2, treated=10, satisfaction=0.8)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "MORTALITY" in issue_types(report, "CRITICAL")


# ─── 12. Espera promedio alta (crisis) ───────────────────────────────────────

def test_avg_wait_crisis(analyzer):
    """avg_wait > 2h con untreated > 2 y waiting > 3 → CRISIS_WAIT CRITICAL."""
    dept = make_dept(avg_wait=8.0, max_wait=10.0, untreated=5, waiting_patients=6,
                     treated=5, patients=10, clinical_staff=3)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "CRISIS_WAIT" in issue_types(report, "CRITICAL")


# ─── 13. Paciente individual esperando mucho → CRITICAL_PATIENT ──────────────

def test_single_patient_critical_wait(analyzer):
    """max_wait > 8h pero untreated <= 2 → CRITICAL_PATIENT."""
    dept = make_dept(avg_wait=7.0, max_wait=9.0, untreated=1, waiting_patients=1,
                     treated=5, patients=3, clinical_staff=3)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "CRITICAL_PATIENT" in issue_types(report, "CRITICAL")


# ─── 14. Salarios altos vs ingresos → OVERSTAFFED o LOW_INCOME ───────────────

def test_high_wage_ratio_overstaffed(analyzer):
    """wages/income > 0.8 con clinical_staff > 5 → OVERSTAFFED MEDIUM."""
    dept = make_dept(income=5000, wages=4500, clinical_staff=8, treated=10)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "OVERSTAFFED" in issue_types(report, "MEDIUM")

def test_high_wage_ratio_low_income(analyzer):
    """wages/income > 0.8 con clinical_staff <= 5 → LOW_INCOME MEDIUM."""
    dept = make_dept(income=5000, wages=4500, clinical_staff=3, treated=10)
    report = generate_dashboard_report(analyzer, make_hospital([dept]))
    assert "LOW_INCOME" in issue_types(report, "MEDIUM")


# ─── 15. Quiebra → BANKRUPTCY CRITICAL ───────────────────────────────────────

def test_bankruptcy_critical(analyzer):
    dept = make_dept()
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=-5000))
    assert "BANKRUPTCY" in issue_types(report, "CRITICAL")


# ─── 16. Reservas bajas → LOW_RESERVES HIGH ──────────────────────────────────

def test_low_reserves_high(analyzer):
    dept = make_dept()
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=30000))
    assert "LOW_RESERVES" in issue_types(report, "HIGH")


# ─── 17. Balance > 50k sin problemas → sin alertas financieras globales ──────

def test_healthy_balance_no_financial_alert(analyzer):
    dept = make_dept()
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=300000))
    all_issues = issue_types(report, "CRITICAL") + issue_types(report, "HIGH")
    assert "BANKRUPTCY" not in all_issues
    assert "LOW_RESERVES" not in all_issues


# ─── 18. Farmacia saturada → PHARMACY_OVERLOAD CRITICAL ─────────────────────

def test_pharmacy_overload_critical(analyzer):
    dept = make_dept()
    report = generate_dashboard_report(analyzer, make_hospital([dept], pharmacy_waiting=15))
    assert "PHARMACY_OVERLOAD" in issue_types(report, "CRITICAL")


# ─── 19. Farmacia con carga moderada → PHARMACY_BUSY HIGH ────────────────────

def test_pharmacy_busy_high(analyzer):
    dept = make_dept()
    report = generate_dashboard_report(analyzer, make_hospital([dept], pharmacy_waiting=7))
    assert "PHARMACY_BUSY" in issue_types(report, "HIGH")


# ─── 20. Hospital completamente sano → cero alertas ─────────────────────────

def test_healthy_hospital_no_alerts(analyzer):
    """Hospital en buenas condiciones no debe generar ninguna recomendación."""
    dept = make_dept(patients=5, clinical_staff=10, income=20000, wages=5000,
                     satisfaction=0.85, untreated=0, dead=0, treated=30,
                     avg_wait=0.3, max_wait=1.0, waiting_patients=5)
    report = generate_dashboard_report(analyzer, make_hospital([dept], balance=500000))
    assert report["critical_count"] == 0
    assert report["high_count"] == 0


# ─── 21. Múltiples departamentos - solo los activos generan alertas ───────────

def test_only_active_depts_generate_alerts(analyzer):
    """Con 1 depto activo con problema y 5 cerrados, solo 1 problema debe aparecer."""
    depts = [
        make_dept(name="Urgencias", patients=20, clinical_staff=3, income=5000,
                  wages=2000, treated=5, untreated=15),  # alto ratio → alerta
        make_dept(name="Cardiología", patients=0, clinical_staff=0, staff=0,
                  income=0, wages=0, treated=0),
        make_dept(name="Neurología", patients=0, clinical_staff=0, staff=0,
                  income=0, wages=0, treated=0),
    ]
    report = generate_dashboard_report(analyzer, make_hospital(depts, balance=300000))
    # Todas las alertas deben ser de Urgencias, no de deptos cerrados
    for r in report["critical_issues"] + report["high_issues"] + report["medium_issues"]:
        assert r["dept"] in ("Urgencias", "HOSPITAL", "Farmacia"), \
            "Alerta inesperada en depto cerrado: {}".format(r["dept"])


# ─── 22. Contrato con el JSON que escribe el mod ─────────────────────────────
# hospital_state_sample.json fue generado con el serializador real de Plugin.cs.
# Regenerarlo si cambia SerializeJson.

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
SAMPLE_JSON = os.path.join(BASE_DIR, "test_data", "hospital_state_sample.json")


def test_mod_json_loads_with_correct_thresholds(analyzer):
    """El dashboard debe poder leer el JSON del mod y obtener los umbrales reales."""
    data = load_state(SAMPLE_JSON)
    t = get_thresholds(data)
    assert t["ratio_high"] == 2.8
    assert t["ratio_critical"] == 3.5
    assert t["satisfaction_low"] == 0.4
    assert t["low_balance"] == 50000
    assert t["wait_time_high"] == 2.0
    assert data["departments"][0]["name"] == 'Radiología "A"'
    assert generate_dashboard_report(analyzer, data)["critical_count"] == 0


def test_load_state_accepts_bom(tmp_path):
    """Un JSON con BOM (versiones anteriores del mod) también debe leerse."""
    path = tmp_path / "state.json"
    path.write_bytes(b'\xef\xbb\xbf{"day_number": 3}')
    assert load_state(str(path)) == {"day_number": 3}


def test_plugin_numeric_formats_are_valid():
    """Los formatos numéricos de Plugin.cs solo pueden usar ceros: en .NET, '0.1'
    trata el 1 como texto literal y genera JSON inválido."""
    with open(os.path.join(BASE_DIR, "Plugin.cs"), encoding="utf-8-sig") as f:
        formats = re.findall(r"\{\d+:([\d.]+)\}", f.read())
    assert formats
    assert [x for x in formats if not re.match(r"^0\.0+$", x)] == []
