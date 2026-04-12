# Preferencias de Desarrollo - Economic IA Manager (Project Hospital)

Este archivo contiene las preferencias y reglas específicas del usuario para el desarrollo de este proyecto.

## Reglas de Codificación
- **Fuente de Verdad**: Siempre consultar y priorizar la estructura definida en los archivos descompilados de `Assembly-CSharp.dll` que se encuentran en la raíz del proyecto.
- **Arquitectura**: Mantener la estructura modular introducida en la v1.2.0 (Models, Utils, Exporters).
- **Compatibilidad**: Restringirse a **.NET 3.5** y **C# 3.0**. Evitar operadores modernos (`?.`, `??`, interpolación de strings `$""`, `var` en algunos contextos, etc.).
- **Reflexión**: Centralizar toda la lógica de acceso a campos privados en `Utils/ReflectionHelper.cs`.

## Flujo de Trabajo
- **Reportes**: Proporcionar un resumen consolidado del progreso cada día (o sesión de trabajo equivalente) en lugar de actualizaciones constantes después de cada pequeño cambio.
- **Idioma**: Toda la documentación interna, comentarios de código relevantes e instrucciones personalizadas deben estar en **español**.
- **Despliegue Automático**: Tras cada compilación exitosa (`dotnet build`), se debe ejecutar el comando de copia al directorio de plugins:
  - **Origen**: `C:\bin\Debug\EconomicIAManager.dll` (Ubicación de compilación actual).
  - **Destino**: `C:\Program Files (x86)\Steam\steamapps\common\Project Hospital\BepInEx\plugins\EconomicIAManager.dll`.

## Direcciones y Rutas de Archivos
- **Archivo de Datos (JSON)**: `C:\Program Files (x86)\Steam\steamapps\common\Project Hospital\hospital_state.json`.
- **Binarios del Mod**: `C:\bin\Debug\EconomicIAManager.dll`.
- **Plugins del Juego**: `C:\Program Files (x86)\Steam\steamapps\common\Project Hospital\BepInEx\plugins\`.
- **Código Fuente**: `C:\Users\doski\ProjHospitalA\EconomicIAManager\`.

## Orden de Prioridad en Desarrollo
1. **Estabilidad**: Verificar siempre que el código compila para .NET 3.5 antes de proponer cambios.
2. **Sincronización**: Asegurar que cualquier cambio en `Models/HospitalSnapshot.cs` se refleje inmediatamente en la lógica de lectura de `dashboard.py`.
3. **Validación**: Tras instalar un nuevo DLL, se debe monitorizar el archivo `hospital_state.json` para verificar que los nuevos campos (ej: `max_wait_time`) se están escribiendo.

## Gestión de Datos (Project Hospital)
- **Tiempo**: Usar siempre `Lopital.DayTime.Instance` para obtener la hora y minutos.
- **Personal**: El conteo de personal debe ser la suma de `m_doctors`, `m_nurses`, `m_labSpecialists` y `m_civilianEmployees`.
- **Localización**: Utilizar `Lopital.StringTable.GetInstance().GetLocalizedText()` para obtener los nombres traducidos de los departamentos.

## Catálogos de API (Diccionario Técnico)
Se han generado catálogos exhaustivos de las **607 clases** de Assembly-CSharp.dll, indexados automáticamente para consultas rápidas.

### Archivos Disponibles
1. **game_api_indexed.json** (Recomendado para IA)
   - Óptimizado para búsquedas rápidas
   - Índices por: categoría, campo, método, clase
   - 527 campos únicos, 507 métodos únicos
   - Ideal para: "¿Dónde está el campo X?", "¿Quién tiene el método Y?"

2. **game_api_catalog.json** (Completo y estructurado)
   - Catálogo JSON exhaustivo de todas las 607 clases
   - Incluye 22 clases prioritarias (economía/control)
   - Ideal para: análisis profundo, automatización

3. **game_api_reference.md** (Documentación legible)
   - Formato Markdown formateado
   - Referencia rápida visual de clases clave
   - Ideal para: lectura humana, exploración visual

4. **game_api_summary.txt** (Resumen textual)
   - Listado completo con estadísticas
   - Fácil de escanear
   - Ideal para: revisión rápida

### Categorías Indexadas
- `budget`: Budget, DailyStatistics, GameDBTweakableInt
- `hospital`: Hospital, HospitalPersistentData, HospitalConfiguration, CurrentHospitalStatus
- `department`: Department, DepartmentPersistentData, DepartmentWorkspaceStatistics
- `patient`: BehaviorPatient, PatientState
- `staff`: EmployeeComponent, BehaviorDoctor, BehaviorNurse, BehaviorLabSpecialist, Behavior, AmbulanceManager
- `time`: DayTime, DayTimePersistentData
- `database`: GameDBDepartment, GameDBTweakableInt, StringTable
- `hiring`: HiringManager
- `insurance`: InsuranceManager

### Cómo Consultar la IA
**Sintaxis recomendada:**
- "Consult game_api_indexed.json: ¿qué campos tiene Budget?"
- "En game_api_indexed.json, busca by_category['budget']"
- "Según game_api_catalog.json, dame la estructura completa de Hospital"

### Actualización del Catálogo
Para regenerar los catálogos (si Assembly-CSharp.dll se actualiza):
```bash
python parse_game_api.py      # Genera catalogo base
python create_indexed_api.py  # Genera índice optimizado
```
