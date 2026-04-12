# Documentación del Proyecto: Economic IA Manager (Mod Project Hospital)

Este proyecto es un sistema de monitoreo y análisis económico y operativo en tiempo real para el videojuego **Project Hospital**. Su propósito es extraer datos internos del motor del juego (Unity 2018 / .NET 3.5) y presentarlos de forma visual para facilitar la toma de decisiones estratégicas.

## 🤖 ¿Qué hace la IA?

La "IA" en este contexto actúa como un **Agente de Inteligencia de Negocios** que opera en tres niveles:

### 1. Extracción y Observación (Data Mod)

El mod residente en el juego utiliza técnicas de **Ingeniería Inversa y Reflexión (Reflection)** para acceder a variables privadas del motor que normalmente no son visibles.

* **Balance Financiero:** Captura el saldo actual del hospital con precisión decimal.
* **Gestión del Tiempo:** Calcula la hora exacta del juego a partir de datos de punto flotante (`currentTimeHours`).
* **Censo de Pacientes:** Monitorea en tiempo real cuántos pacientes hay en cada departamento (Emergencias, Radiología, etc.).
* **Análisis de Personal por Turnos:** Identifica y cuenta médicos, enfermeras y administrativos, diferenciando si están asignados al turno de **Día** o de **Noche**.

### 2. Procesamiento y Análisis Operativo

Una vez extraídos los datos, el sistema calcula métricas clave de eficiencia:

* **Ratio Paciente/Personal:** Calcula la carga de trabajo por empleado en cada departamento.
* **Detección de Saturación:** Identifica automáticamente si un departamento está en estado de **"OVERLOADED"** (Sobrecargado) basado en umbrales configurables (ej: más de 3 pacientes por empleado).
* **Histórico de Carga:** Mantiene una memoria de los últimos estados del hospital para analizar tendencias de crecimiento o colapso.

### 3. Visualización y Dashboard (dashboard.py)

Los datos se exportan a un archivo JSON optimizado que es consumido por una interfaz externa:

* **Panel de Control:** Muestra el balance, la hora del juego y gráficas de carga.
* **Alertas Visuales:** Resalta en rojo los departamentos que requieren atención inmediata o contratación de nuevo personal.
* **Predicción de Necesidades:** Permite al jugador anticiparse a las puntas de pacientes del turno nocturno.

## 🛠️ Tecnologías Utilizadas

* **C# / .NET 3.5:** Mod compatible con el motor legacy del juego.
* **Harmony:** Para inyectar lógica en el ciclo de actualización del juego.
* **Reflection Caching:** Sistema de optimización que evita caídas de FPS al cachear los accesos a la memoria.
* **Python / Flask:** Servidor externo para la visualización de datos sin afectar el rendimiento del juego.

---
*Este sistema permite transformar la gestión del hospital de una reactiva a una proactiva, optimizando cada dólar invertido en personal.*
