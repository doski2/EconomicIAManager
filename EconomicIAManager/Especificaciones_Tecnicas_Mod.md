# Especificaciones Técnicas de Ingeniería Inversa - Project Hospital Mod (Economic IA Manager)

## 1. Estructura de Memoria y Acceso a Datos (Actualizado v1.6.9)

A través de escaneos profundos y reflexión (Reflection) con sistema de caché, hemos mapeado las rutas críticas:

### 1.1. Objeto Hospital (Raíz)

- **Namespace:** Lopital
- **Clase:** Lopital.Hospital
- **Acceso:** Propiedad estática Instance (Lopital.Hospital.Instance)
- **Gestión de Departamentos:** Se accede vía Hospital.Instance.m_departments (List<Department>).

### 1.2. Economía y Presupuesto

- **Clase base:** HospitalPersistentData (en Hospital.Instance.m_state)
- **Ruta:** m_state.m_budget
- **Campo Crítico:** m_currentBalance (Tipo: int / Int32).
  - *Nota:* Se detectó que el motor usa int y no long para el balance actual.

### 1.3. Gestión del Tiempo (DayTime)

- **Ruta:** Lopital.DayTime.Instance
- **Campo de Tiempo Real:** m_persistentData.m_currentTimeHours (Tipo: double).
- **Lógica de Conversión:** Horas = Floor(Value), Minutos = Floor((Value - Horas) * 60).
- *Nota:* No existen propiedades Hour o Minute directas accesibles por reflexión estándar en todas las versiones.

### 1.4. Identificación de Departamentos (Localización)

- **Namespace:** Lopital
- **Clase Contenedora:** DepartmentPersistentData
- **Ruta de Acceso (v1.6.9):**
  1. `m_departmentType` (Tipo: GameDBPointer<GameDBDepartment>)
  2. `m_id` (Tipo: ID)
  3. `ToString()` -> Clave de localización (ej: "DEPT_EMERGENCY")
- **Método de Localización:** `StringTable.GetInstance().GetLocalizedText(idString)`

### 1.5. Estructura de Personal (RRHH)

- **Contenedor:** Department.m_departmentPersistentData
- **Jerarquía de Acceso al Personal:**
  1. m_doctors / m_nurses / m_labSpecialists / m_civilianEmployees
  2. Cada lista es procesada por `ReflectionHelper.CountStaffByShift` para discernir entre turno de día y noche.

## 2. Optimizaciones de Arquitectura (v1.3.1)

- **Caché de Reflexión:** Uso de Dictionary<string, FieldInfo> y PropertyInfo para evitar escaneos repetitivos de CPU.
- **Configuración Externa:** Archivo JSON en `BepInEx/config/com.doski.economiacamanager.json`.

## 3. Compatibilidad de Entorno

- **Motor:** Unity 2018.2.17
- **Runtime:** .NET 3.5 (Legacy)
- **Regla de Oro:** Evitar interpolación $"", operadores ?. / ?? y var en tipos complejos para asegurar compatibilidad con el compilador del juego.

---
*Documento actualizado tras la estabilización de v1.6.9.*
