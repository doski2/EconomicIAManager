# -*- coding: utf-8 -*-
"""
Game API Indexed Generator
Crea un JSON optimizado para búsquedas rápidas de IA
Indexado por categoría, función y campo
"""

import json
import os

CATALOG_FILE = r"c:\Users\doski\ProjHospitalA\game_api_catalog.json"
OUTPUT_FILE = r"c:\Users\doski\ProjHospitalA\game_api_indexed.json"

# Categorización manual de clases
CATEGORY_MAP = {
    "budget": ["Budget", "DailyStatistics", "GameDBTweakableInt"],
    "hospital": ["Hospital", "HospitalPersistentData", "HospitalConfiguration", "CurrentHospitalStatus"],
    "department": ["Department", "DepartmentPersistentData", "DepartmentWorkspaceStatistics"],
    "patient": ["BehaviorPatient", "PatientState"],
    "staff": ["EmployeeComponent", "BehaviorDoctor", "BehaviorNurse", "BehaviorLabSpecialist", 
              "Behavior", "AmbulanceManager"],
    "time": ["DayTime", "DayTimePersistentData"],
    "database": ["GameDBDepartment", "GameDBTweakableInt", "StringTable"],
    "hiring": ["HiringManager"],
    "insurance": ["InsuranceManager"]
}

def load_catalog():
    """Carga el catálogo original"""
    with open(CATALOG_FILE, 'r', encoding='utf-8') as f:
        return json.load(f)

def create_indexed_catalog(catalog):
    """Crea un catálogo indexado para búsquedas rápidas"""
    
    all_classes = {**catalog.get("priority", {}), **catalog.get("all_classes", {})}
    
    indexed = {
        "metadata": {
            "generated": "2026-03-10",
            "description": "Optimized API index for IA queries",
            "total_classes": len(all_classes),
            "indexed_categories": len(CATEGORY_MAP)
        },
        
        # Índice por categoría
        "by_category": {},
        
        # Búsqueda rápida por clase
        "by_class": {},
        
        # Búsqueda por campo (reverse index)
        "by_field": {},
        
        # Búsqueda por método
        "by_method": {},
        
        # Referencia rápida (mapeo nombre -> categoría)
        "class_categories": {}
    }
    
    # Construir índices
    for category, class_names in CATEGORY_MAP.items():
        indexed["by_category"][category] = {}
        
        for class_name in class_names:
            if class_name not in all_classes:
                continue
            
            class_info = all_classes[class_name]
            
            # Agregar a categoría
            indexed["by_category"][category][class_name] = {
                "file": class_info.get("file"),
                "base_class": class_info.get("base_class"),
                "field_count": len(class_info.get("fields", [])),
                "method_count": len(class_info.get("methods", [])),
                "property_count": len(class_info.get("properties", []))
            }
            
            # Mapeo de clase a categoría
            indexed["class_categories"][class_name] = category
            
            # Índice completo por clase
            indexed["by_class"][class_name] = class_info
            
            # Índice reverso de campos
            for field in class_info.get("fields", []):
                if field not in indexed["by_field"]:
                    indexed["by_field"][field] = []
                indexed["by_field"][field].append({
                    "class": class_name,
                    "category": category
                })
            
            # Índice reverso de métodos
            for method in class_info.get("methods", []):
                if method not in indexed["by_method"]:
                    indexed["by_method"][method] = []
                indexed["by_method"][method].append({
                    "class": class_name,
                    "category": category
                })
    
    return indexed

def save_indexed_catalog(indexed):
    """Guarda el catálogo indexado"""
    with open(OUTPUT_FILE, 'w', encoding='utf-8') as f:
        json.dump(indexed, f, indent=2, ensure_ascii=False)
    
    print(f"[+] Catálogo indexado guardado: {OUTPUT_FILE}")
    
    # Estadísticas
    print("\n[*] Estadísticas:")
    print(f"    - Categorías: {len(indexed['by_category'])}")
    print(f"    - Clases indexadas: {len(indexed['by_class'])}")
    print(f"    - Campos únicos: {len(indexed['by_field'])}")
    print(f"    - Métodos únicos: {len(indexed['by_method'])}")
    
    # Desglose por categoría
    print("\n[*] Clases por categoría:")
    for cat, classes in indexed['by_category'].items():
        print(f"    {cat}: {len(classes)} clases")

def main():
    print("[*] Creando catálogo indexado optimizado para IA...\n")
    
    if not os.path.exists(CATALOG_FILE):
        print(f"[!] Archivo no encontrado: {CATALOG_FILE}")
        return
    
    # Cargar y procesar
    catalog = load_catalog()
    indexed = create_indexed_catalog(catalog)
    save_indexed_catalog(indexed)
    
    print("\n[+] ¡Completado!")

if __name__ == "__main__":
    main()
