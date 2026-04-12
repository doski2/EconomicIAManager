# -*- coding: utf-8 -*-
"""
Game API Catalog Generator
Extrae información de las clases de Assembly-CSharp.dll
Enfocado en economía, hospital, departamentos y estadísticas
"""

import os
import re
import json

# Directorio con los archivos .cs
ASSEMBLY_DIR = r"c:\Users\doski\ProjHospitalA\Assembly-CSharp.dll"
OUTPUT_DIR = r"c:\Users\doski\ProjHospitalA"

# Clases relevantes para economía/control
PRIORITY_CLASSES = {
    "Hospital", "Budget", "Department", "DepartmentPersistentData",
    "Patient", "BehaviorPatient", "Employee", "EmployeeComponent",
    "DailyStatistics", "HospitalPersistentData", "CurrentHospitalStatus",
    "HospitalConfiguration", "DayTime", "DayTimePersistentData",
    "GameDBDepartment", "StringTable", "GameDBTweakableInt",
    "Behavior", "BehaviorDoctor", "BehaviorNurse", "BehaviorLabSpecialist",
    "InsuranceManager", "HiringManager", "AmbulanceManager",
    "DoctorsStatistics", "DepartmentWorkspaceStatistics",
    "PatientState", "BedReservation", "ExaminationType"
}

def extract_class_info(filepath):
    """Extrae información de una clase C#"""
    try:
        with open(filepath, 'r', encoding='utf-8', errors='ignore') as f:
            content = f.read()
    except (IOError, OSError):
        return None
    
    # Buscar la clase principal
    class_match = re.search(r'(?:public\s+)?(?:sealed\s+)?(?:abstract\s+)?class\s+(\w+)(?:\s*:\s*([^{]+))?', content)
    if not class_match:
        return None
    
    class_name = class_match.group(1)
    base_class = class_match.group(2).strip() if class_match.group(2) else None
    
    # Extraer campos privados y públicos
    fields_raw = re.findall(r'(?:public|private|protected)?\s+(?:static\s+)?(?:readonly\s+)?(\w+)\s+([a-zA-Z_]\w*)\s*[=;]', content)
    fields = [f"{ftype} {fname}" for ftype, fname in fields_raw]
    
    # Extraer propiedades
    properties = re.findall(r'(?:public|private)\s+(?:\w+)\s+(\w+)\s*\{\s*(?:get|set)', content)
    
    # Extraer métodos importantes
    methods = re.findall(r'(?:public|private)\s+(?:static\s+)?(?:void|[\w<>\[\]]+)\s+(\w+)\s*\(', content)
    
    return {
        "name": class_name,
        "file": os.path.basename(filepath),
        "base_class": base_class,
        "fields": list(set(fields)) if fields else [],
        "properties": list(set(properties)) if properties else [],
        "methods": list(set(methods)) if methods else [],
        "is_priority": class_name in PRIORITY_CLASSES
    }

def parse_assembly_directory():
    """Escanea todo el directorio Assembly-CSharp.dll"""
    catalog = {}
    priority_classes = {}
    
    print(f"[*] Leyendo archivos de {ASSEMBLY_DIR}...")
    
    if not os.path.exists(ASSEMBLY_DIR):
        print(f"[!] Directorio no encontrado: {ASSEMBLY_DIR}")
        return None, None
    
    for file in os.listdir(ASSEMBLY_DIR):
        if file.endswith('.cs'):
            filepath = os.path.join(ASSEMBLY_DIR, file)
            info = extract_class_info(filepath)
            
            if info:
                class_name = info["name"]
                catalog[class_name] = info
                
                if info.get("is_priority"):
                    priority_classes[class_name] = info
                    print(f"[+] {class_name} (PRIORITY)")
    
    print(f"\n[*] Total clases encontradas: {len(catalog)}")
    print(f"[*] Clases de prioridad: {len(priority_classes)}")
    
    return catalog, priority_classes

def generate_json_catalog(catalog, priority_classes):
    """Genera catálogo JSON"""
    output = {
        "metadata": {
            "total_classes": len(catalog),
            "priority_classes": len(priority_classes),
            "generated": "2026-03-10"
        },
        "priority": {k: v for k, v in sorted(priority_classes.items())},
        "all_classes": {k: v for k, v in sorted(catalog.items())}
    }
    
    filepath = os.path.join(OUTPUT_DIR, "game_api_catalog.json")
    with open(filepath, 'w', encoding='utf-8') as f:
        json.dump(output, f, indent=2, ensure_ascii=False)
    
    print(f"[*] Catálogo JSON guardado: {filepath}")
    return filepath

def generate_text_summary(catalog, priority_classes):
    """Genera resumen de texto legible"""
    lines = []
    lines.append("=" * 80)
    lines.append("GAME API CATALOG - PROJECT HOSPITAL")
    lines.append("=" * 80)
    lines.append("")
    
    lines.append("CLASES DE PRIORIDAD (Control Económico)")
    lines.append("-" * 80)
    
    for class_name in sorted(priority_classes.keys()):
        info = priority_classes[class_name]
        lines.append(f"\n[{class_name}]")
        lines.append(f"  Archivo: {info['file']}")
        if info['base_class']:
            lines.append(f"  Hereda de: {info['base_class']}")
        
        if info['fields']:
            fields_str = ', '.join(info['fields'][:10])
            lines.append(f"  Campos: {fields_str}")
            if len(info['fields']) > 10:
                lines.append(f"           ... y {len(info['fields']) - 10} más")
        
        if info['properties']:
            props_str = ', '.join(info['properties'][:8])
            lines.append(f"  Props: {props_str}")
            if len(info['properties']) > 8:
                lines.append(f"         ... y {len(info['properties']) - 8} más")
        
        if info['methods']:
            methods_str = ', '.join(info['methods'][:8])
            lines.append(f"  Métodos: {methods_str}")
            if len(info['methods']) > 8:
                lines.append(f"           ... y {len(info['methods']) - 8} más")
    
    lines.append("\n" + "=" * 80)
    lines.append(f"TODAS LAS CLASES ({len(catalog)} total)")
    lines.append("-" * 80)
    
    for class_name in sorted(catalog.keys()):
        info = catalog[class_name]
        prefix = "[PRIORITY]" if info.get('is_priority') else "          "
        lines.append(f"{prefix} {class_name} ({len(info['fields'])} fields, {len(info['methods'])} methods)")
    
    filepath = os.path.join(OUTPUT_DIR, "game_api_summary.txt")
    with open(filepath, 'w', encoding='utf-8') as f:
        f.write("\n".join(lines))
    
    print(f"[*] Resumen TXT guardado: {filepath}")
    return filepath

def generate_markdown_docs(priority_classes):
    """Genera documentación Markdown"""
    lines = []
    lines.append("# Game API Documentation - Project Hospital")
    lines.append("")
    lines.append("## Core Classes for Economic Control")
    lines.append("")
    
    for class_name in sorted(priority_classes.keys()):
        info = priority_classes[class_name]
        lines.append(f"### `{class_name}`")
        lines.append(f"- **File**: `{info['file']}`")
        
        if info['base_class']:
            lines.append(f"- **Inherits from**: `{info['base_class']}`")
        
        lines.append("")
        
        if info['fields']:
            lines.append("**Fields:**")
            for field in info['fields'][:15]:
                lines.append(f"- `{field}`")
            if len(info['fields']) > 15:
                lines.append(f"- ... and {len(info['fields']) - 15} more")
            lines.append("")
        
        if info['properties']:
            lines.append("**Properties:**")
            for prop in info['properties'][:12]:
                lines.append(f"- `{prop}`")
            if len(info['properties']) > 12:
                lines.append(f"- ... and {len(info['properties']) - 12} more")
            lines.append("")
        
        if info['methods']:
            lines.append("**Key Methods:**")
            for method in info['methods'][:12]:
                lines.append(f"- `{method}()`")
            if len(info['methods']) > 12:
                lines.append(f"- ... and {len(info['methods']) - 12} more")
            lines.append("")
        
        lines.append("---")
        lines.append("")
    
    filepath = os.path.join(OUTPUT_DIR, "game_api_reference.md")
    with open(filepath, 'w', encoding='utf-8') as f:
        f.write("\n".join(lines))
    
    print(f"[*] Documentación MD guardada: {filepath}")
    return filepath

def main():
    print("\n[*] Iniciando parseo de Assembly-CSharp.dll...\n")
    
    # Parsear
    catalog, priority_classes = parse_assembly_directory()
    
    if not catalog:
        print("[!] No se pudo leer el directorio")
        return
    
    # Generar salidas
    print("\n[*] Generando catálogos...\n")
    generate_json_catalog(catalog, priority_classes)
    generate_text_summary(catalog, priority_classes)
    generate_markdown_docs(priority_classes)
    
    print("\n[+] ¡Completado! Archivos generados:")
    print("    - game_api_catalog.json")
    print("    - game_api_summary.txt")
    print("    - game_api_reference.md")

if __name__ == "__main__":
    main()
