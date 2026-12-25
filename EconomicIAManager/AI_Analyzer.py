# -*- coding: utf-8 -*-
from datetime import datetime

# Defaults mirror AnalysisThresholds.cs — overridden by thresholds block in hospital_state.json
DEFAULT_THRESHOLDS = {
    'ratio_critical': 3.5,
    'ratio_high': 2.8,
    'satisfaction_low': 0.4,
    'wage_ratio_high': 0.8,
    'wait_time_high': 2.0,
    'critical_max_wait': 8.0,
    'low_balance': 50000,
}


def get_thresholds(hospital_data):
    """Read thresholds from mod JSON; fall back to defaults."""
    t = dict(DEFAULT_THRESHOLDS)
    if hospital_data and 'thresholds' in hospital_data:
        src = hospital_data['thresholds']
        if 'abandon_warning' in src:
            t['wait_time_high'] = float(src['abandon_warning'])
        if 'ratio_high' in src:
            t['ratio_high'] = float(src['ratio_high'])
        if 'ratio_critical' in src:
            t['ratio_critical'] = float(src['ratio_critical'])
        if 'satisfaction_low' in src:
            t['satisfaction_low'] = float(src['satisfaction_low'])
        if 'low_balance' in src:
            t['low_balance'] = float(src['low_balance'])
    return t


def is_department_inactive(dept):
    """Same criteria used by dashboard and analyzer."""
    clinical_staff = dept.get('clinical_staff', dept.get('staff', 0))
    return (clinical_staff == 0
            and dept.get('patients', 0) == 0
            and dept.get('income_today', 0) == 0
            and dept.get('treated_today', 0) == 0)


class HospitalAnalyzer:
    """Analizador inteligente de datos hospitalarios para recomendaciones IA"""

    def __init__(self):
        self.thresholds = dict(DEFAULT_THRESHOLDS)

    def analyze(self, hospital_data):
        """Analizar datos diarios y generar recomendaciones inteligentes"""
        recommendations = []

        if not hospital_data:
            return recommendations

        self.thresholds = get_thresholds(hospital_data)
        departments = hospital_data.get('departments', [])
        balance = hospital_data.get('hospital_balance', 0)
        pharmacy_waiting = hospital_data.get('pharmacy_waiting', 0)
        low_balance = self.thresholds['low_balance']

        for dept in departments:
            dept_name = dept.get('name', '?')

            if is_department_inactive(dept):
                continue

            patients = dept.get('patients', 0)
            clinical_staff = dept.get('clinical_staff', dept.get('staff', 0))
            income = dept.get('income_today', 0)
            wages = dept.get('wages_today', 0)
            satisfaction = dept.get('satisfaction_today', 0.0)
            untreated = dept.get('untreated_today', 0)
            dead = dept.get('dead_today', 0)
            treated = dept.get('treated_today', 0)
            avg_wait = dept.get('avg_wait_time', 0.0)
            max_wait = dept.get('max_wait_time', 0.0)
            waiting_count = dept.get('waiting_patients', 0)

            ratio = patients / clinical_staff if clinical_staff > 0 else 0
            ratio_triggered = False       # blocks duplicate UNDERSTAFFED
            ratio_critical_raised = False # blocks duplicate wait alerts
            wait_alert_raised = False

            # === RATIO ===
            if ratio > self.thresholds['ratio_critical']:
                ratio_triggered = True
                ratio_critical_raised = True
                efficiency_score = treated / max(1, patients)

                if income > 0 and wages > 0:
                    wage_ratio = wages / income
                    can_afford = (balance > low_balance) and (wage_ratio < 0.85)

                    if can_afford and efficiency_score < 0.6:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'OVERLOADED',
                            'msg': 'Ratio critico {:.2f} - CONTRATAR URGENTE'.format(ratio),
                            'action': 'Contratar 1-2 empleados inmediatamente en {}'.format(dept_name)
                        })
                    else:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'OVERLOADED',
                            'msg': 'Ratio critico {:.2f} - MEJORAR PROCESOS'.format(ratio),
                            'action': 'Aumentar eficiencia (protocolos, equipos) antes de contratar'
                        })
                else:
                    recommendations.append({
                        'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'OVERLOADED',
                        'msg': 'Ratio critico {:.2f} - CONTRATAR'.format(ratio),
                        'action': 'Necesita 1-2 empleados mas en {}'.format(dept_name)
                    })

            elif ratio > self.thresholds['ratio_high']:
                ratio_triggered = True
                recommendations.append({
                    'dept': dept_name, 'priority': 'HIGH', 'issue': 'HIGH_LOAD',
                    'msg': 'Ratio alto {:.2f}'.format(ratio),
                    'action': 'Considerar contratacion en {} si persiste'.format(dept_name)
                })

            # === SATISFACCION ===
            quality_issue_raised = False
            if treated > 0 and satisfaction < self.thresholds['satisfaction_low']:
                if dead > 0:
                    quality_issue_raised = True
                    recommendations.append({
                        'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'QUALITY_ISSUE',
                        'msg': 'Satisfaccion baja + muertes',
                        'action': 'URGENTE: Revisar protocolos medicos y diagnosticos en {}'.format(dept_name)
                    })
                elif avg_wait > self.thresholds['wait_time_high']:
                    wait_alert_raised = True
                    recommendations.append({
                        'dept': dept_name, 'priority': 'HIGH', 'issue': 'SLOW_SERVICE',
                        'msg': 'Baja satisfaccion por esperas largas',
                        'action': 'Accelerar procesos o contratar en {}'.format(dept_name)
                    })
                else:
                    recommendations.append({
                        'dept': dept_name, 'priority': 'HIGH', 'issue': 'LOW_SATISFACTION',
                        'msg': 'Satisfaccion muy baja {:.0f}%'.format(satisfaction * 100),
                        'action': 'Investigar causas de insatisfaccion en {}'.format(dept_name)
                    })

            # === PRODUCTIVIDAD ===
            if untreated > 0 and not ratio_triggered:
                if ratio < 2.5:
                    recommendations.append({
                        'dept': dept_name, 'priority': 'MEDIUM', 'issue': 'EFFICIENCY',
                        'msg': '{} pacientes sin tratar (ratio bajo {:.1f})'.format(untreated, ratio),
                        'action': 'Mejorar velocidad de atencion en {} (no falta personal)'.format(dept_name)
                    })
                else:
                    recommendations.append({
                        'dept': dept_name, 'priority': 'HIGH', 'issue': 'UNDERSTAFFED',
                        'msg': '{} pacientes sin atender'.format(untreated),
                        'action': 'Contratar urgente en {} - falta capacidad'.format(dept_name)
                    })

            # === MORTALIDAD ===
            if dead > 0 and not quality_issue_raised:
                recommendations.append({
                    'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'MORTALITY',
                    'msg': '{} paciente(s) fallecido(s)'.format(dead),
                    'action': 'REVISAR: diagnosticos correctos y procedimientos medicos en {}'.format(dept_name)
                })

            # === FINANCIERO DEPARTAMENTO ===
            if income > 0 and wages > 0:
                wage_ratio = wages / income
                if wage_ratio > self.thresholds['wage_ratio_high']:
                    if clinical_staff > 5:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'MEDIUM', 'issue': 'OVERSTAFFED',
                            'msg': 'Salarios {:.0f}% de ingresos'.format(wage_ratio * 100),
                            'action': 'Descargar personal inferior en {} - demasiado costoso'.format(dept_name)
                        })
                    else:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'MEDIUM', 'issue': 'LOW_INCOME',
                            'msg': 'Salarios altos vs ingresos',
                            'action': 'Mejorar tarifas o velocidad de atencion en {}'.format(dept_name)
                        })

            # === ESPERA (skip if satisfaction already raised wait, or ratio is critical) ===
            if not wait_alert_raised and not ratio_critical_raised:
                if avg_wait > self.thresholds['wait_time_high']:
                    if untreated > 2 and waiting_count > 3:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'CRISIS_WAIT',
                            'msg': 'CRISIS: Espera promedio {:.1f}h ({} esperando)'.format(avg_wait, waiting_count),
                            'action': 'INMEDIATO: Contratar o delegacion de casos en {}'.format(dept_name)
                        })
                    elif max_wait > self.thresholds['critical_max_wait']:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'CRITICAL', 'issue': 'CRITICAL_PATIENT',
                            'msg': 'CRITICO: Paciente esperando {:.1f}h (promedio {:.1f}h)'.format(max_wait, avg_wait),
                            'action': 'Atender urgente el paciente en espera en {}'.format(dept_name)
                        })
                    else:
                        recommendations.append({
                            'dept': dept_name, 'priority': 'HIGH', 'issue': 'LONG_WAIT',
                            'msg': 'Espera promedio {:.1f}h - {} pacientes esperando'.format(avg_wait, waiting_count),
                            'action': 'Acelerar diagnosticos/tratamientos en {}'.format(dept_name)
                        })

        # === FARMACIA ===
        if pharmacy_waiting > 10:
            recommendations.append({
                'dept': 'Farmacia', 'priority': 'CRITICAL', 'issue': 'PHARMACY_OVERLOAD',
                'msg': 'Farmacia saturada: {} recetas pendientes'.format(pharmacy_waiting),
                'action': 'Contratar mas farmaceuticos o aumentar stock'
            })
        elif pharmacy_waiting > 5:
            recommendations.append({
                'dept': 'Farmacia', 'priority': 'HIGH', 'issue': 'PHARMACY_BUSY',
                'msg': 'Farmacia con carga alta: {} esperando'.format(pharmacy_waiting),
                'action': 'Vigilar farmacia - posible saturacion proxima'
            })

        # === FINANCIERO GLOBAL ===
        if balance < 0:
            recommendations.append({
                'dept': 'HOSPITAL', 'priority': 'CRITICAL', 'issue': 'BANKRUPTCY',
                'msg': 'Hospital en QUIEBRA: ${:,.0f}'.format(balance),
                'action': 'URGENTE: Reducir costos o aumentar precios inmediatamente'
            })
        elif balance < low_balance:
            recommendations.append({
                'dept': 'HOSPITAL', 'priority': 'HIGH', 'issue': 'LOW_RESERVES',
                'msg': 'Reservas bajas: ${:,.0f}'.format(balance),
                'action': 'Presupuesto ajustado - Evitar contrataciones altas'
            })

        return recommendations

    def analyze_trend(self, load_history, days=7):
        """Detect rising patient load from load_history written by the mod."""
        trends = []
        if not load_history or len(load_history) < days:
            return trends

        recent = load_history[-days:]
        if len(recent) < 4:
            return trends

        avg_old = sum(recent[:-3]) / float(max(1, len(recent[:-3])))
        avg_new = sum(recent[-3:]) / 3.0

        if avg_new > avg_old * 1.2:
            trends.append({
                'type': 'INCREASING_LOAD',
                'msg': 'Carga aumentando {:.0f}% ({} -> {} pacientes)'.format(
                    (avg_new / max(avg_old, 1) - 1) * 100,
                    int(avg_old), int(avg_new))
            })
        return trends


def generate_dashboard_report(analyzer, hospital_data):
    """Generar reporte para el dashboard con recomendaciones priorizadas"""
    try:
        recommendations = analyzer.analyze(hospital_data)

        critical = [r for r in recommendations if r['priority'] == 'CRITICAL']
        high     = [r for r in recommendations if r['priority'] == 'HIGH']
        medium   = [r for r in recommendations if r['priority'] == 'MEDIUM']

        critical.sort(key=lambda x: x.get('issue', ''))
        high.sort(key=lambda x: x.get('issue', ''))

        trends = analyzer.analyze_trend(hospital_data.get('load_history', []))

        return {
            'critical_count': len(critical),
            'high_count': len(high),
            'medium_count': len(medium),
            'critical_issues': critical,
            'high_issues': high,
            'medium_issues': medium,
            'trends': trends,
            'timestamp': datetime.now().isoformat()
        }

    except Exception:
        return {
            'critical_count': 0, 'high_count': 0, 'medium_count': 0,
            'critical_issues': [], 'high_issues': [], 'medium_issues': [],
            'trends': [],
            'timestamp': datetime.now().isoformat()
        }
