# -*- coding: utf-8 -*-
import json
from datetime import datetime

class HospitalAnalyzer:
    """Analizador inteligente de datos hospitalarios para recomendaciones IA"""
    
    def __init__(self):
        self.thresholds = {
            'ratio_critical': 3.5,
            'ratio_high': 2.8,
            'satisfaction_low': 0.4,
            'wage_ratio_high': 0.8,
            'wait_time_high': 6.0
        }
    
    def analyze(self, hospital_data):
        """Analizar datos diarios y generar recomendaciones inteligentes"""
        recommendations = []
        
        if not hospital_data:
            return recommendations
        
        departments = hospital_data.get('departments', [])
        balance = hospital_data.get('hospital_balance', 0)
        pharmacy_waiting = hospital_data.get('pharmacy_waiting', 0)
        
        for dept in departments:
            dept_name = dept.get('name', '?')
            
            # Extraer datos del departamento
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
            
            # FIX: Saltar departamentos totalmente inactivos (no abiertos aún)
            # Un depto cerrado tiene todo a 0 — no hay nada que analizar
            if clinical_staff == 0 and patients == 0 and income == 0 and treated == 0:
                continue
            
            ratio = patients / clinical_staff if clinical_staff > 0 else 0
            ratio_triggered = False  # Para evitar duplicar alerta de untreated
            
            # === ANÁLISIS INTELIGENTE DE RATIO ===
            if ratio > self.thresholds['ratio_critical']:
                ratio_triggered = True
                efficiency_score = treated / max(1, patients)
                
                if income > 0 and wages > 0:
                    wage_ratio = wages / income
                    can_afford = (balance > 50000) and (wage_ratio < 0.85)
                    
                    if can_afford and efficiency_score < 0.6:
                        recommendations.append({
                            'dept': dept_name,
                            'priority': 'CRITICAL',
                            'issue': 'OVERLOADED',
                            'msg': 'Ratio critico {:.2f} - CONTRATAR URGENTE'.format(ratio),
                            'action': 'Contratar 1-2 empleados inmediatamente en {}'.format(dept_name)
                        })
                    else:
                        recommendations.append({
                            'dept': dept_name,
                            'priority': 'CRITICAL',
                            'issue': 'OVERLOADED',
                            'msg': 'Ratio critico {:.2f} - MEJORAR PROCESOS'.format(ratio),
                            'action': 'Aumentar eficiencia (protocolos, equipos) antes de contratar'
                        })
                else:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'CRITICAL',
                        'issue': 'OVERLOADED',
                        'msg': 'Ratio critico {:.2f} - CONTRATAR'.format(ratio),
                        'action': 'Necesita 1-2 empleados mas en {}'.format(dept_name)
                    })
            
            elif ratio > self.thresholds['ratio_high']:
                ratio_triggered = True
                recommendations.append({
                    'dept': dept_name,
                    'priority': 'HIGH',
                    'issue': 'HIGH_LOAD',
                    'msg': 'Ratio alto {:.2f}'.format(ratio),
                    'action': 'Considerar contratacion en {} si persiste'.format(dept_name)
                })
            
            # === ANÁLISIS DE SATISFACCIÓN ===
            # Solo alertar si hay pacientes ya tratados (satisfaction 0.0 con 0 tratados = aún no hay dato real)
            quality_issue_raised = False
            if treated > 0 and satisfaction < self.thresholds['satisfaction_low']:
                if dead > 0:
                    quality_issue_raised = True
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'CRITICAL',
                        'issue': 'QUALITY_ISSUE',
                        'msg': 'Satisfaccion baja + muertes',
                        'action': 'URGENTE: Revisar protocolos medicos y diagnosticos en {}'.format(dept_name)
                    })
                elif avg_wait > 6.0:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'HIGH',
                        'issue': 'SLOW_SERVICE',
                        'msg': 'Baja satisfaccion por esperas largas',
                        'action': 'Accelerar procesos o contratar en {}'.format(dept_name)
                    })
                else:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'HIGH',
                        'issue': 'LOW_SATISFACTION',
                        'msg': 'Satisfaccion muy baja {:.0f}%'.format(satisfaction * 100),
                        'action': 'Investigar causas de insatisfaccion en {}'.format(dept_name)
                    })
            
            # === ANÁLISIS DE PRODUCTIVIDAD ===
            # FIX: No duplicar alerta si ya se generó OVERLOADED por ratio
            if untreated > 0 and not ratio_triggered:
                if ratio < 2.5:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'MEDIUM',
                        'issue': 'EFFICIENCY',
                        'msg': '{} pacientes sin tratar (ratio bajo {:.1f})'.format(untreated, ratio),
                        'action': 'Mejorar velocidad de atencion en {} (no falta personal)'.format(dept_name)
                    })
                else:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'HIGH',
                        'issue': 'UNDERSTAFFED',
                        'msg': '{} pacientes sin atender'.format(untreated),
                        'action': 'Contratar urgente en {} - falta capacidad'.format(dept_name)
                    })
            
            # === ANÁLISIS DE MORTALIDAD ===
            # Skip if QUALITY_ISSUE was already raised for this dept (same root cause, avoids duplicate critical)
            if dead > 0 and not quality_issue_raised:
                recommendations.append({
                    'dept': dept_name,
                    'priority': 'CRITICAL',
                    'issue': 'MORTALITY',
                    'msg': '{} paciente(s) fallecido(s)'.format(dead),
                    'action': 'REVISAR: diagnosticos correctos y procedimientos medicos en {}'.format(dept_name)
                })
            
            # === ANÁLISIS FINANCIERO DEL DEPARTAMENTO ===
            if income > 0 and wages > 0:
                wage_ratio = wages / income
                if wage_ratio > self.thresholds['wage_ratio_high']:
                    if clinical_staff > 5:
                        recommendations.append({
                            'dept': dept_name,
                            'priority': 'MEDIUM',
                            'issue': 'OVERSTAFFED',
                            'msg': 'Salarios {:.0f}% de ingresos'.format(wage_ratio * 100),
                            'action': 'Descargar personal inferior en {} - demasiado costoso'.format(dept_name)
                        })
                    else:
                        recommendations.append({
                            'dept': dept_name,
                            'priority': 'MEDIUM',
                            'issue': 'LOW_INCOME',
                            'msg': 'Salarios altos vs ingresos',
                            'action': 'Mejorar tarifas o velocidad de atencion en {}'.format(dept_name)
                        })
            
            # === ANÁLISIS DE ESPERA ===
            if avg_wait > self.thresholds['wait_time_high']:
                if untreated > 2 and waiting_count > 3:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'CRITICAL',
                        'issue': 'CRISIS_WAIT',
                        'msg': 'CRISIS: Espera promedio {:.1f}h ({} esperando)'.format(avg_wait, waiting_count),
                        'action': 'INMEDIATO: Contratar o delegacion de casos en {}'.format(dept_name)
                    })
                elif max_wait > 8.0:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'CRITICAL',
                        'issue': 'CRITICAL_PATIENT',
                        'msg': 'CRITICO: Paciente esperando {:.1f}h (promedio {:.1f}h)'.format(max_wait, avg_wait),
                        'action': 'Atender urgente el paciente en espera en {}'.format(dept_name)
                    })
                else:
                    recommendations.append({
                        'dept': dept_name,
                        'priority': 'HIGH',
                        'issue': 'LONG_WAIT',
                        'msg': 'Espera promedio {:.1f}h - {} pacientes esperando'.format(avg_wait, waiting_count),
                        'action': 'Acelerar diagnosticos/tratamientos en {}'.format(dept_name)
                    })
        
        # === ANÁLISIS DE FARMACIA (v1.9.6) ===
        if pharmacy_waiting > 10:
            recommendations.append({
                'dept': 'Farmacia',
                'priority': 'CRITICAL',
                'issue': 'PHARMACY_OVERLOAD',
                'msg': 'Farmacia saturada: {} recetas pendientes'.format(pharmacy_waiting),
                'action': 'Contratar mas farmaceuticos o aumentar stock'
            })
        elif pharmacy_waiting > 5:
            recommendations.append({
                'dept': 'Farmacia',
                'priority': 'HIGH',
                'issue': 'PHARMACY_BUSY',
                'msg': 'Farmacia con carga alta: {} esperando'.format(pharmacy_waiting),
                'action': 'Vigilar farmacia - posible saturacion proxima'
            })
        
        # === ANÁLISIS FINANCIERO GLOBAL ===
        if balance < 0:
            recommendations.append({
                'dept': 'HOSPITAL',
                'priority': 'CRITICAL',
                'issue': 'BANKRUPTCY',
                'msg': 'Hospital en QUIEBRA: ${:,.0f}'.format(balance),
                'action': 'URGENTE: Reducir costos o aumentar precios inmediatamente'
            })
        elif balance < 50000:
            recommendations.append({
                'dept': 'HOSPITAL',
                'priority': 'HIGH',
                'issue': 'LOW_RESERVES',
                'msg': 'Reservas bajas: ${:,.0f}'.format(balance),
                'action': 'Presupuesto ajustado - Evitar contrataciones altas'
            })
        
        return recommendations
    
    def analyze_trend(self, historical_data, days=7):
        """Analizar tendencias en datos historicos"""
        trends = []
        
        if len(historical_data) < days:
            return trends
        
        recent = historical_data[-days:]
        
        # Detectar cargas crecientes
        avg_ratio_old = sum(d.get('avg_ratio', 0) for d in recent[:-3]) / max(1, len(recent[:-3]))
        avg_ratio_new = sum(d.get('avg_ratio', 0) for d in recent[-3:]) / 3.0
        
        if avg_ratio_new > avg_ratio_old * 1.2:
            trends.append({
                'type': 'INCREASING_LOAD',
                'msg': 'Carga aumentando - Tendencia al alza en pacientes/personal'
            })
        
        return trends


def generate_dashboard_report(analyzer, hospital_data):
    """Generar reporte para el dashboard con recomendaciones priorizadas"""
    
    try:
        recommendations = analyzer.analyze(hospital_data)
        
        # Separar por prioridad
        critical = [r for r in recommendations if r['priority'] == 'CRITICAL']
        high = [r for r in recommendations if r['priority'] == 'HIGH']
        medium = [r for r in recommendations if r['priority'] == 'MEDIUM']
        
        # Ordenar por tipo de problema
        critical.sort(key=lambda x: x.get('issue', ''))
        high.sort(key=lambda x: x.get('issue', ''))
        
        return {
            'critical_count': len(critical),
            'high_count': len(high),
            'medium_count': len(medium),
            'critical_issues': critical,
            'high_issues': high,
            'medium_issues': medium,
            'timestamp': datetime.now().isoformat()
        }
    
    except Exception:
        return {
            'critical_count': 0,
            'high_count': 0,
            'medium_count': 0,
            'critical_issues': [],
            'high_issues': [],
            'medium_issues': [],
            'timestamp': datetime.now().isoformat()
        }
