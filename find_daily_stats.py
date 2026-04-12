# -*- coding: utf-8 -*-
"""
Buscar clases de estadísticas del final del día
"""
import json

with open('game_api_indexed.json', 'r', encoding='utf-8') as f:
    api = json.load(f)

print("=== CLASES CON ESTADÍSTICAS DIARIAS ===\n")

# Clases prioritarias que pueden contener estadísticas
stats_keywords = ['Statistic', 'DailyStatistics', 'Summary', 'Report']

for class_name in sorted(api['by_class'].keys()):
    info = api['by_class'][class_name]
    
    # Buscar si contiene keywords de estadísticas
    if any(kw in class_name for kw in stats_keywords):
        print(f"[{class_name}]")
        print(f"  Archivo: {info['file']}")
        
        fields = info.get('fields', [])
        if fields:
            print(f"  Campos ({len(fields)} total):")
            for field in fields[:15]:
                print(f"    - {field}")
            if len(fields) > 15:
                print(f"    ... y {len(fields) - 15} más")
        
        methods = info.get('methods', [])
        if methods:
            print(f"  Métodos: {', '.join(methods[:5])}...")
        
        print()

# También buscar en by_category
print("\n=== ESTADÍSTICAS POR CATEGORÍA ===\n")
for category, classes in api['by_category'].items():
    if 'statistic' in category.lower() or any('Statistic' in c for c in classes):
        print(f"Categoría: {category}")
        for class_name in classes:
            print(f"  - {class_name}")
        print()
