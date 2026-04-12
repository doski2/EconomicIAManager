# -*- coding: utf-8 -*-
"""
AI Analyzer for Project Hospital
v1.9.0 - Intelligent recommendations engine
Analiza históricos diarios y propone decisiones estratégicas
"""

import json
import os
from datetime import datetime
from collections import defaultdict

SUMMARY_DIR = "C:/Program Files (x86)/Steam/steamapps/common/Project Hospital"
HISTORY_FILE = os.path.join(SUMMARY_DIR, "hospital_analysis_history.json")

class HospitalAnalyzer:
    def __init__(self):
        self.history = self.load_history()
        self.daily_data = []
    
    def load_history(self):
        """Cargar histórico si existe"""
        if os.path.exists(HISTORY_FILE):
            try:
                with open(HISTORY_FILE, 'r', encoding='utf-8') as f:
                    return json.load(f)
            except (IOError, json.JSONDecodeError):
                return {'summary_days': [], 'recommendations': []}
        return {'summary_days': [], 'recommendations': []}
    
    def save_history(self):
        """Guardar análisis en histórico"""
        with open(HISTORY_FILE, 'w', encoding='utf-8') as f:
            json.dump(self.history, f, indent=2, ensure_ascii=False)
    
    def analyze(self, daily_summary):
        """Analizar un resumen diario y generar recomendaciones"""
        if not daily_summary or not daily_summary.get('departments'):
            return []
        
        recommendations = []
        
        # Análisis por departamento
        for dept in daily_summary['departments']:
            deptName = dept.get('name', 'Unknown')
            avgRatio = dept.get('avg_ratio', 0)
            untreated = dept.get('untreated_patients', 0)
            deadPatients = dept.get('dead_patients', 0)
            satisfactionPatients = dept.get('satisfaction_patients', 0.5)
            
            # Análisis de carga
            if avgRatio > 3.5:
                recommendations.append({
                    'department': deptName,
                    'priority': 'CRITICAL',
                    'issue': 'OVERLOADED',
                    'message': f'{deptName}: Ratio crítico {avgRatio:.2f} - Necesita 1-2 empleados más',
                    'action': f'Contratar al menos 1 médico/enfermero en {deptName}'
                })
            elif avgRatio > 2.8:
                recommendations.append({
                    'department': deptName,
                    'priority': 'HIGH',
                    'issue': 'OVERLOAD_WARNING',
                    'message': f'{deptName}: Ratio elevado {avgRatio:.2f} - Considerar contratación',
                    'action': f'Evaluar contratación de personal en {deptName}'
                })
            
            # Análisis de satisfacción
            if satisfactionPatients < 0.4:
                recommendations.append({
                    'department': deptName,
                    'priority': 'HIGH',
                    'issue': 'LOW_SATISFACTION',
                    'message': f'{deptName}: Muy baja satisfacción de pacientes ({satisfactionPatients*100:.0f}%)',
                    'action': f'Aumentar personal o mejorar eficiencia en {deptName}'
                })
            
            # Análisis de abandonos
            if untreated > 0:
                recommendations.append({
                    'department': deptName,
                    'priority': 'MEDIUM',
                    'issue': 'PATIENT_ABANDONMENT',
                    'message': f'{deptName}: {untreated} pacientes abandonados hoy',
                    'action': f'Mejorar tiempos de atención en {deptName}'
                })
            
            # Análisis de mortalidad
            if deadPatients > 0:
                recommendations.append({
                    'department': deptName,
                    'priority': 'CRITICAL',
                    'issue': 'MORTALITY',
                    'message': f'{deptName}: {deadPatients} pacientes fallecido(s) - Revisar protocolos',
                    'action': f'Investigar causas de muerte en {deptName}'
                })
        
        # Análisis global
        overall = daily_summary.get('overall', {})
        totalProfit = overall.get('daily_profit', 0)
        totalWages = overall.get('total_wages', 0)
        totalIncome = overall.get('total_income', 0)
        
        if totalIncome > 0:
            wageRatio = totalWages / totalIncome
            if wageRatio > 0.8:
                recommendations.append({
                    'department': 'HOSPITAL',
                    'priority': 'MEDIUM',
                    'issue': 'HIGH_WAGE_RATIO',
                    'message': 'Salarios 80% de ingresos - Revisar eficiencia global',
                    'action': 'Optimizar procesos para aumentar ingresos o reducir gastos'
                })
        
        if totalProfit < 0:
            recommendations.append({
                'department': 'HOSPITAL',
                'priority': 'CRITICAL',
                'issue': 'NEGATIVE_PROFIT',
                'message': f'Pérdida de ${abs(totalProfit):,} hoy - Situación financiera crítica',
                'action': 'Tomar acciones inmediatas: cortar gastos o aumentar ingresos'
            })
        
        return recommendations
    
    def analyze_trend(self, days=7):
        """Analizar tendencias en los últimos N días"""
        if len(self.history.get('summary_days', [])) < 2:
            return []
        
        recent = self.history['summary_days'][-days:]
        trends = []
        
        if len(recent) < 2:
            return []
        
        # Agrupar por departamento
        dept_trends = defaultdict(list)
        for day_data in recent:
            for dept in day_data.get('departments', []):
                name = dept.get('name')
                dept_trends[name].append(dept)
        
        # Análisis de tendencias
        for dept_name, dept_list in dept_trends.items():
            if len(dept_list) < 2:
                continue
            
            ratios = [d.get('avg_ratio', 0) for d in dept_list]
            untreated_list = [d.get('untreated_patients', 0) for d in dept_list]
            
            # Tendencia de ratio
            ratio_trend = sum(ratios[-3:]) / len(ratios[-3:]) if len(ratios) >= 3 else ratios[-1]
            first_ratio = ratios[0]
            
            if ratio_trend > first_ratio * 1.2:
                trends.append({
                    'department': dept_name,
                    'trend': 'INCREASING_LOAD',
                    'message': f'{dept_name}: Carga aumentando {((ratio_trend/first_ratio - 1)*100):.0f}%',
                    'recommendation': 'Prepararse para contratar más personal'
                })
            
            # Tendencia de abandonos
            if sum(untreated_list) > 0:
                trends.append({
                    'department': dept_name,
                    'trend': 'CHRONIC_ABANDONMENT',
                    'message': f'{dept_name}: {sum(untreated_list)} abandonos en últimos {len(untreated_list)} días',
                    'recommendation': 'Problema persistente - Acciones urgentes necesarias'
                })
        
        return trends

def generate_dashboard_report(analyzer, daily_summary):
    """Generar reporte para mostrar en dashboard"""
    recommendations = analyzer.analyze(daily_summary)
    
    # Priorizar por severidad
    critical = [r for r in recommendations if r.get('priority') == 'CRITICAL']
    high = [r for r in recommendations if r.get('priority') == 'HIGH']
    medium = [r for r in recommendations if r.get('priority') == 'MEDIUM']
    
    report = {
        'generated_at': datetime.now().isoformat(),
        'total_recommendations': len(recommendations),
        'critical_count': len(critical),
        'high_count': len(high),
        'medium_count': len(medium),
        'critical_issues': [{'dept': r['department'], 'msg': r['message'], 'action': r['action']} for r in critical[:5]],
        'high_issues': [{'dept': r['department'], 'msg': r['message']} for r in high[:3]],
        'all_recommendations': recommendations
    }
    
    return report

if __name__ == "__main__":
    analyzer = HospitalAnalyzer()
    print("[*] AI Analyzer v1.9.0 ready for hospital analysis")
