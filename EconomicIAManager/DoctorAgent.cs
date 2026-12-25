using GLib;
using Lopital;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using EconomicIAManager.Models;
using EconomicIAManager.Utils;

namespace EconomicIAManager
{
    /// <summary>
    /// Agente médico. En modo automático (F9), abrir la ficha de un paciente controlado
    /// se lo asigna; puede llevar varios a la vez y F11 los suelta a todos.
    /// Por cada decisión el mod escribe doctor_case_ID.json, doctor_agent.py responde en
    /// doctor_action_ID.json y aquí se valida y se ejecuta.
    /// Pide pruebas mientras queden síntomas ocultos y, con diagnóstico, trata los visibles.
    /// Diagnóstico, ingresos, cirugías y altas son siempre del jugador.
    /// Un síntoma de peligro alto que solo puede resolver el jugador detiene las pruebas y se avisa.
    /// Solo se exporta lo que ve el jugador: nunca la enfermedad real ni los síntomas ocultos.
    /// </summary>
    public class DoctorAgent
    {
        private enum Phase { WaitingTurn, WaitingAgent, WaitingResult, Parked }
        private enum Status { Working, NeedsPlayer, Ready }

        private class Case
        {
            public uint id;
            public string name = "";
            public Phase phase = Phase.WaitingTurn;
            public Status status = Status.Working;
            public string note = "";
            public int urgency;             // 0 nada, Urgent o CodeBlue
            public string urgentText = "";
            public bool playerMustAct;
            public string requestId = "";
            public string orderId = "";
            public bool orderIsTreatment;
            public int symptomsBefore;
            public int lostPolls;
            public int orders;
            public int timeouts;
            public float phaseStart;
            public float nextCheck;
        }

        private const float PollSeconds = 0.5f;
        private const float ReviewSeconds = 5f;   // sin nada que pedir: revisar con menos frecuencia
        private const float AgentTimeoutSeconds = 30f;
        private const int MaxTimeouts = 3;
        private const float MessageSeconds = 20f;
        private const double AliveSeconds = 10.0;
        private const int NamesShown = 4;
        private const int UrgentShown = 3;
        private const int Urgent = 1;             // peligro alto sin tratar
        private const int CodeBlue = 2;           // ya ha colapsado o puede morir
        private const int LineLength = 110;       // letras que caben a lo ancho del cuadro en pantalla

        private readonly string folder;
        private readonly string logPath;
        private readonly string alivePath;
        private readonly string pythonPath;
        private readonly string scriptPath;
        private readonly int maxOrders;
        private readonly List<Case> cases = new List<Case>();

        private Process agentProcess;
        private bool automatic;
        private uint openCardId;
        private int cursor;
        private float clock;
        private float nextPoll;
        private float messageUntil;
        private string message = "";
        private string statusText = "";

        public DoctorAgent(string folder, string python, string script, int maxOrders)
        {
            this.folder = folder;
            this.maxOrders = Math.Max(1, maxOrders);
            pythonPath = python;
            scriptPath = script;
            logPath    = Path.Combine(folder, "doctor_log.txt");
            alivePath  = Path.Combine(folder, "doctor_agent_alive.txt");
            DeleteAllFiles();
        }

        /// <summary>Texto para la pantalla; vacío si no hay nada que mostrar.</summary>
        public string StatusText { get { return statusText; } }

        /// <summary>Algún paciente ha colapsado o puede morir.</summary>
        public bool HasCodeBlue
        {
            get { return cases.Exists(delegate(Case c) { return c.urgency == CodeBlue; }); }
        }

        // ─── Órdenes del jugador ──────────────────────────────────────────────

        public void ToggleAutomatic()
        {
            if (automatic) {
                automatic = false;
                Log("modo automático apagado; sigue con los " + cases.Count + " pacientes que ya lleva.");
            } else if (IsAgentAlive() || StartAgent()) {
                automatic = true;
                openCardId = 0;
                Log("modo automático encendido: abre la ficha de un paciente que controles.");
            }
            UpdateStatusText();
        }

        public void ReleaseAll()
        {
            if (!automatic && cases.Count == 0) return;
            automatic = false;
            int count = cases.Count;
            cases.Clear();
            DeleteAllFiles();
            Log("detenido; " + count + " pacientes sueltos, siguen bajo tu control.");
            UpdateStatusText();
        }

        // ─── Ciclo ────────────────────────────────────────────────────────────

        public void Tick(float realSeconds)
        {
            clock += realSeconds;
            if (clock >= nextPoll) {
                nextPoll = clock + PollSeconds;
                if (automatic) CheckOpenCard();
                UpdateStatusText();
            }
            // Como mucho un paciente por fotograma: consultar las pruebas es costoso
            for (int i = 0; i < cases.Count; i++) {
                cursor = (cursor + 1) % cases.Count;
                Case c = cases[cursor];
                if (clock < c.nextCheck) continue;
                c.nextCheck = clock + PollSeconds;
                try {
                    Attend(c);
                } catch (Exception e) {
                    Park(c, "error: " + e.Message);
                }
                break;
            }
        }

        private void CheckOpenCard()
        {
            try {
                CharacterPanelController panel = CharacterPanelController.Instance;
                Entity entity = (panel != null && panel.gameObject.activeInHierarchy) ? panel.Character : null;
                BehaviorPatient patient = (entity != null) ? entity.GetComponent<BehaviorPatient>() : null;
                if (patient == null) {
                    openCardId = 0;
                    return;
                }
                uint id = GetEntityId(entity);
                bool justOpened = id != openCardId;
                openCardId = id;

                string name = GetEntityName(entity);
                Case known = cases.Find(delegate(Case c) { return c.id == id && c.name == name; });
                if (known != null) {
                    // Volver a abrir la ficha reanuda a un paciente parado
                    if (justOpened && known.phase == Phase.Parked) {
                        known.orders = 0;
                        known.timeouts = 0;
                        SetWorking(known);
                        Log(name + ": reanudado.");
                    }
                    return;
                }
                if (WhyLeave(patient) != null) return;
                Case added = new Case();
                added.id = id;
                added.name = name;
                cases.Add(added);
                Log(name + ": asignado.");
            } catch (Exception e) {
                automatic = false;
                Log("error al leer la ficha: " + e.Message + ". Modo automático apagado.");
            }
        }

        /// <summary>Motivo para no atender (o soltar) a un paciente; null si se le puede atender.</summary>
        private static string WhyLeave(BehaviorPatient patient)
        {
            HospitalizationComponent bed = patient.GetComponent<HospitalizationComponent>();
            if (patient.GetState() == PatientState.Dead || patient.m_state.m_deathTriggered
                || (bed != null && bed.m_state.m_dead)) return "ha fallecido.";
            if (patient.m_state.m_sentHome || patient.GetState() == PatientState.Leaving
                || patient.GetState() == PatientState.Left) return "se marcha del hospital.";
            if (patient.GetControlMode() != PatientControlMode.PlayerControl) return "ya no lo controlas.";
            if (patient.m_state.m_medicalCondition == null) return "no tiene ningún caso médico.";
            return null;
        }

        private void Attend(Case c)
        {
            Entity entity = EntityManager.GetInstance().GetEntity(c.id);
            BehaviorPatient patient = (entity != null) ? entity.GetComponent<BehaviorPatient>() : null;
            // El nombre detecta que se ha cargado otra partida con el mismo id
            string leave = (patient == null || GetEntityName(entity) != c.name)
                ? "ya no está en el hospital." : WhyLeave(patient);
            if (leave != null) {
                DeleteFiles(c);
                cases.Remove(c);
                Log(c.name + ": " + leave);
                return;
            }

            UpdateUrgency(c, patient);
            if (c.phase == Phase.WaitingTurn) {
                if (NeedsDecision(patient)) SendCase(c, patient);
                else SetNote(c, Status.Working, DescribeWait(patient));
            } else if (c.phase == Phase.WaitingAgent) {
                if (!NeedsDecision(patient)) {
                    DeleteFiles(c);
                    SetWorking(c);
                } else if (File.Exists(ActionPath(c))) {
                    ReadAction(c, patient);
                } else if (clock - c.phaseStart > AgentTimeoutSeconds) {
                    DeleteFiles(c);
                    c.timeouts++;
                    if (c.timeouts >= MaxTimeouts) {
                        Park(c, "doctor_agent.py no responde.");
                    } else {
                        if (!IsAgentAlive()) StartAgent();
                        SetWorking(c);
                    }
                }
            } else if (c.phase == Phase.WaitingResult) {
                CheckResult(c, patient);
            }
        }

        // ─── Urgencias ────────────────────────────────────────────────────────

        // Se revisa siempre, también con el paciente ocupado o parado
        private void UpdateUrgency(Case c, BehaviorPatient patient)
        {
            bool hospitalized = patient.GetComponent<HospitalizationComponent>().IsHospitalized();
            bool diagnosed = IsDiagnosed(patient);
            int worst = 0;
            bool playerMustAct = false;
            List<string> parts = new List<string>();
            foreach (Symptom s in patient.m_state.m_medicalCondition.m_symptoms) {
                bool untreated = IsUntreated(patient, s);
                int urgency = UrgencyOf(s, untreated);
                if (urgency == 0) continue;
                worst = Math.Max(worst, urgency);
                if (diagnosed && untreated && s.m_symptom.Entry.Hazard == SymptomHazard.High
                        && OnlyPlayerCanTreat(s.m_symptom.Entry, hospitalized))
                    playerMustAct = true;
                parts.Add(DescribeUrgent(s));
            }
            string text = string.Join("; ", parts.ToArray());
            if (text.Length > 0 && !diagnosed) text += " (sin diagnóstico)";
            c.playerMustAct = playerMustAct;
            if (c.urgency == worst && c.urgentText == text) return;
            c.urgency = worst;
            c.urgentText = text;
            // Al registro, sin mensaje: en pantalla ya tiene su propia línea
            WriteLog(worst > 0 ? UrgentLine(c) : c.name + ": ya no hay urgencia.");
        }

        // Solo mira síntomas visibles y si hay riesgo, como el icono que parpadea en la ficha.
        // La hora del colapso o de la muerte no la ve el jugador: no se usa.
        private static int UrgencyOf(Symptom s, bool untreated)
        {
            if (s.m_hidden || !s.m_spawned || !s.m_active) return 0;
            if (s.m_fromCollapse || s.m_symptom.Entry.RiskOfDeathEndHours > 0f) return CodeBlue;
            return (untreated && s.m_symptom.Entry.Hazard == SymptomHazard.High) ? Urgent : 0;
        }

        private static bool OnlyPlayerCanTreat(GameDBSymptom symptom, bool hospitalized)
        {
            bool any = false;
            foreach (DatabaseEntryRef<GameDBTreatment> r in symptom.Treatments) {
                if (r.Entry == null) continue;
                if (WhyPlayerDecides(r.Entry, hospitalized) == null) return false;
                any = true;
            }
            return any;
        }

        private static string DescribeUrgent(Symptom s)
        {
            List<string> names = new List<string>();
            if (s.m_symptom.Entry.Treatments != null) {
                foreach (DatabaseEntryRef<GameDBTreatment> r in s.m_symptom.Entry.Treatments)
                    if (r.Entry != null) names.Add(NameOf(r.Entry));
            }
            string text = NameOf(s.m_symptom.Entry);
            if (names.Count > 0) text += ", necesita " + string.Join(" o ", names.ToArray());
            if (!s.m_fromCollapse && s.m_collapseTriggerTimeHours > 0f) text += ", riesgo de colapso";
            return text;
        }

        private static string UrgentLine(Case c)
        {
            return (c.urgency == CodeBlue ? "¡¡CÓDIGO AZUL!! " : "URGENTE: ") + c.name + ": " + c.urgentText;
        }

        // ─── Mod → agente ─────────────────────────────────────────────────────

        private void SendCase(Case c, BehaviorPatient patient)
        {
            CultureInfo ic = CultureInfo.InvariantCulture;
            MedicalCondition condition = patient.m_state.m_medicalCondition;
            ProcedureQueue queue = GetProcedures(patient).m_state.m_procedureQueue;
            int hidden = CountHidden(patient);
            bool diagnosed = IsDiagnosed(patient);

            // En modo experto el juego no da la lista de diagnósticos: el agente tampoco la recibe
            List<GameDBMedicalCondition> diagnoses = new List<GameDBMedicalCondition>();
            if (!IsExpertMode(patient)) {
                foreach (PossibleDiagnosis p in condition.m_possibleDiagnoses) diagnoses.Add(p.m_diagnosis.Entry);
            }

            List<string> examsJson = new List<string>();
            // Si espera una cirugía o un ingreso urgente, ni pruebas ni tratamientos leves que lo retrasen
            if (hidden != 0 && !c.playerMustAct) {
                FakeMap<GameDBExamination, ProcedureSceneAvailability> exams = GetExaminations(patient);
                for (int i = 0; i < exams.Count; i++) {
                    GameDBExamination exam = exams.KeyAt(i);
                    if (!CanOrder(patient, exam, exams.ValueAt(i))) continue;
                    examsJson.Add(string.Format(ic,
                        "{{\"id\":\"{0}\",\"name\":\"{1}\",\"cost\":{2},\"discomfort\":{3}," +
                        "\"duration_hours\":{4:0.00},\"covers\":{5}}}",
                        Plugin.EscapeJson(IdOf(exam)), Plugin.EscapeJson(NameOf(exam)), exam.Cost,
                        (int)exam.DiscomfortLevel, exam.DurationHours, CountDiagnosesUsing(diagnoses, exam)));
                }
            }

            List<string> treatmentsJson = new List<string>();
            if (diagnosed) {
                FakeMap<GameDBTreatment, ProcedureSceneAvailability> treatments = GetTreatments(patient);
                for (int i = 0; i < treatments.Count; i++) {
                    GameDBTreatment t = treatments.KeyAt(i);
                    int hazard = WorstHazardTreated(patient, t);
                    if (c.playerMustAct && hazard < (int)SymptomHazard.High) continue;
                    if (hazard < 0 || WhyNotOrder(patient, t, treatments.ValueAt(i)) != null) continue;
                    treatmentsJson.Add(string.Format(ic,
                        "{{\"id\":\"{0}\",\"name\":\"{1}\",\"cost\":{2},\"discomfort\":{3},\"hazard\":{4}}}",
                        Plugin.EscapeJson(IdOf(t)), Plugin.EscapeJson(NameOf(t)), t.Cost,
                        (int)t.DiscomfortLevel, hazard));
                }
            }

            if (examsJson.Count == 0 && treatmentsJson.Count == 0) {
                if (c.playerMustAct) SetNote(c, Status.NeedsPlayer, "pruebas detenidas, decide tú: " + c.urgentText + ".");
                else Review(c, patient, queue, hidden, diagnosed);
                c.nextCheck = clock + ReviewSeconds;
                return;
            }
            if (c.orders >= maxOrders) {
                Park(c, "tope de " + maxOrders + " órdenes; NO dar el alta sin revisarlo. Reabre su ficha para seguir.");
                return;
            }

            List<string> symptoms = new List<string>();
            foreach (Symptom s in condition.m_symptoms) {
                if (s.m_hidden || !s.m_spawned) continue;
                symptoms.Add(string.Format(ic, "{{\"id\":\"{0}\",\"name\":\"{1}\",\"hazard\":{2}}}",
                    Plugin.EscapeJson(IdOf(s.m_symptom.Entry)), Plugin.EscapeJson(NameOf(s.m_symptom.Entry)),
                    (int)s.m_symptom.Entry.Hazard));
            }
            List<string> diagnosesJson = new List<string>();
            foreach (GameDBMedicalCondition d in diagnoses) {
                diagnosesJson.Add(string.Format(ic, "{{\"id\":\"{0}\",\"name\":\"{1}\"}}",
                    Plugin.EscapeJson(IdOf(d)), Plugin.EscapeJson(NameOf(d))));
            }

            c.requestId = Guid.NewGuid().ToString("N");
            c.symptomsBefore = symptoms.Count;
            Plugin.WriteJsonAtomic(CasePath(c), string.Format(ic,
                "{{\"request_id\":\"{0}\",\"patient\":\"{1}\",\"symptoms\":[{2}]," +
                "\"possible_diagnoses\":[{3}],\"examinations\":[{4}]," +
                "\"diagnosed\":{5},\"treatments\":[{6}],\"hidden_symptoms\":{7}}}",
                c.requestId, Plugin.EscapeJson(c.name),
                string.Join(",", symptoms.ToArray()), string.Join(",", diagnosesJson.ToArray()),
                string.Join(",", examsJson.ToArray()),
                diagnosed ? "true" : "false", string.Join(",", treatmentsJson.ToArray()), hidden));
            SetPhase(c, Phase.WaitingAgent);
        }

        /// <summary>No queda nada que pedir: decir si está listo o qué falta. Se repite por si cambia.</summary>
        private void Review(Case c, BehaviorPatient patient, ProcedureQueue queue, int hidden, bool diagnosed)
        {
            string hiddenText = (hidden < 0) ? "quedan síntomas ocultos"
                : (hidden == 1) ? "queda 1 síntoma oculto" : "quedan " + hidden + " síntomas ocultos";
            if (hidden != 0 && queue.m_labProcedures.Count > 0) {
                SetNote(c, Status.Working, "espera resultados del laboratorio.");
                return;
            }
            if (!diagnosed) {
                SetNote(c, Status.NeedsPlayer, hidden == 0
                    ? "elige el diagnóstico (todos los síntomas descubiertos)."
                    : "elige el diagnóstico (" + hiddenText + " y no hay más pruebas).");
                return;
            }
            List<string> untreated = new List<string>();
            foreach (Symptom s in patient.m_state.m_medicalCondition.m_symptoms)
                if (IsUntreated(patient, s)) untreated.Add(DescribeUntreated(patient, s));
            List<string> missing = new List<string>();
            if (hidden != 0) missing.Add(hiddenText + " sin pruebas disponibles");
            if (untreated.Count > 0) missing.Add("sin tratar: " + string.Join(", ", untreated.ToArray()));
            if (missing.Count > 0) {
                SetNote(c, Status.NeedsPlayer, "NO dar el alta, " + string.Join("; ", missing.ToArray()) + ".");
                return;
            }
            // El juego también da por tratado un síntoma con el tratamiento en marcha
            SetNote(c, Status.Ready, patient.GetComponent<HospitalizationComponent>().IsHospitalized()
                ? "todo tratado; está ingresado, espera al aviso del juego para el alta."
                : "LISTO PARA EL ALTA, todos los síntomas descubiertos y tratados.");
        }

        // Visible, con tratamiento conocido y sin ninguno pedido, en marcha ni terminado
        private static bool IsUntreated(BehaviorPatient patient, Symptom s)
        {
            if (s.m_hidden || !s.m_spawned) return false;
            DatabaseEntryRef<GameDBTreatment>[] treatments = s.m_symptom.Entry.Treatments;
            if (treatments == null || treatments.Length == 0) return false;
            ProcedureQueue queue = GetProcedures(patient).m_state.m_procedureQueue;
            GameDBTreatment stay = patient.GetComponent<HospitalizationComponent>().GetHospitalizationTreatment();
            foreach (DatabaseEntryRef<GameDBTreatment> r in treatments) {
                if (r.Entry != null && (r.Entry == stay || queue.HasPlannedTreatment(r.Entry)
                        || queue.HasActiveTreatment(r.Entry) || queue.HasFinishedTreatment(r.Entry)))
                    return false;
            }
            return true;
        }

        // Mayor peligro entre los síntomas sin tratar que trata; -1 si no trata ninguno
        private static int WorstHazardTreated(BehaviorPatient patient, GameDBTreatment treatment)
        {
            string id = IdOf(treatment);
            int worst = -1;
            foreach (Symptom s in patient.m_state.m_medicalCondition.m_symptoms) {
                if (!IsUntreated(patient, s)) continue;
                foreach (DatabaseEntryRef<GameDBTreatment> r in s.m_symptom.Entry.Treatments) {
                    if (r.Entry != null && IdOf(r.Entry) == id)
                        worst = Math.Max(worst, (int)s.m_symptom.Entry.Hazard);
                }
            }
            return worst;
        }

        // ─── Agente → juego ───────────────────────────────────────────────────

        private void ReadAction(Case c, BehaviorPatient patient)
        {
            string json = File.ReadAllText(ActionPath(c), Encoding.UTF8);
            DeleteFiles(c);
            c.timeouts = 0;
            string action = ModConfig.ExtractString(json, "action", "");
            string wanted = ModConfig.ExtractString(json, "target_id", "");
            string reason = ModConfig.ExtractString(json, "reason", "");
            if (ModConfig.ExtractString(json, "request_id", "") != c.requestId) {
                SetWorking(c);
                return;
            }
            if (action == "order_exam" && c.playerMustAct) {
                SetWorking(c); // la urgencia apareció mientras decidía el agente
                return;
            }
            string orderName;
            if (action == "order_exam") orderName = OrderExam(c, patient, wanted);
            else if (action == "order_treatment") orderName = OrderTreatment(c, patient, wanted);
            else {
                Park(c, "acción no permitida: " + action);
                return;
            }
            if (orderName == null) return; // ya se ha avisado del motivo

            c.orderId = wanted;
            c.orderIsTreatment = action == "order_treatment";
            c.lostPolls = 0;
            c.orders++;
            SetPhase(c, Phase.WaitingResult);
            SetNote(c, Status.Working, "pidió " + orderName + ". Motivo: " + reason);
        }

        /// <summary>Pide la prueba y devuelve su nombre, o null si no se pudo.</summary>
        private string OrderExam(Case c, BehaviorPatient patient, string wanted)
        {
            // Se vuelve a consultar: la disponibilidad puede haber cambiado
            FakeMap<GameDBExamination, ProcedureSceneAvailability> exams = GetExaminations(patient);
            for (int i = 0; i < exams.Count; i++) {
                GameDBExamination exam = exams.KeyAt(i);
                if (IdOf(exam) != wanted || !CanOrder(patient, exam, exams.ValueAt(i))) continue;
                patient.ScheduleExamination(i); // la misma función que el botón de la ficha
                if (GetProcedures(patient).m_state.m_procedureQueue.HasPlannedExamination(exam)) return NameOf(exam);
                Park(c, "el juego no aceptó " + NameOf(exam) + "; revisa su ficha.");
                return null;
            }
            Park(c, "la prueba " + wanted + " no está disponible.");
            return null;
        }

        /// <summary>Pide el tratamiento y devuelve su nombre, o null si no se pudo.</summary>
        private string OrderTreatment(Case c, BehaviorPatient patient, string wanted)
        {
            if (!IsDiagnosed(patient)) {
                Park(c, "no se piden tratamientos sin diagnóstico.");
                return null;
            }
            FakeMap<GameDBTreatment, ProcedureSceneAvailability> treatments = GetTreatments(patient);
            for (int i = 0; i < treatments.Count; i++) {
                GameDBTreatment treatment = treatments.KeyAt(i);
                if (IdOf(treatment) != wanted || WhyNotOrder(patient, treatment, treatments.ValueAt(i)) != null) continue;
                patient.ScheduleTreatment(i); // la misma función que el botón de la ficha
                if (GetProcedures(patient).m_state.m_procedureQueue.HasPlannedTreatment(treatment)) return NameOf(treatment);
                Park(c, "el juego no aceptó " + NameOf(treatment) + "; revisa su ficha.");
                return null;
            }
            Park(c, "el tratamiento " + wanted + " no está disponible.");
            return null;
        }

        private void CheckResult(Case c, BehaviorPatient patient)
        {
            ProcedureQueue queue = GetProcedures(patient).m_state.m_procedureQueue;
            string name;
            if (c.orderIsTreatment) {
                GameDBTreatment treatment = Database.Instance.GetEntry<GameDBTreatment>(c.orderId);
                name = NameOf(treatment);
                if (queue.HasFinishedTreatment(treatment) || queue.HasActiveTreatment(treatment)) {
                    SetWorking(c);
                    Log(c.name + ": tratamiento en marcha o terminado, " + name + ".");
                    return;
                }
            } else {
                GameDBExamination exam = Database.Instance.GetEntry<GameDBExamination>(c.orderId);
                name = NameOf(exam);
                if (queue.HasFinishedExamination(exam)) {
                    int visible = 0;
                    foreach (Symptom s in patient.m_state.m_medicalCondition.m_symptoms)
                        if (!s.m_hidden && s.m_spawned) visible++;
                    SetWorking(c);
                    Log(c.name + ": prueba terminada, " + name + ". Síntomas visibles: "
                        + c.symptomsBefore + " -> " + visible + ".");
                    return;
                }
            }
            // La orden ya no está pendiente, en curso ni en el laboratorio: se canceló.
            // Se espera unos segundos porque el juego tarda en pasar de un paso al siguiente.
            bool lost = NeedsDecision(patient) && queue.m_labProcedures.Count == 0;
            c.lostPolls = lost ? c.lostPolls + 1 : 0;
            if (c.lostPolls >= 10) Park(c, name + " no llegó a realizarse.");
        }

        // ─── Consultas al juego ───────────────────────────────────────────────

        private static ProcedureComponent GetProcedures(BehaviorPatient patient)
        {
            return patient.GetComponent<ProcedureComponent>();
        }

        private static bool NeedsDecision(BehaviorPatient patient)
        {
            // Con diagnóstico el juego no siempre marca al paciente como "esperando al jugador"
            PatientState state = patient.GetState();
            bool waiting = IsDiagnosed(patient)
                || patient.m_state.m_waitingForPlayer
                || state == PatientState.BlockedByAmbiguousResults
                || state == PatientState.BlockedByComplicatedDiagnosis;
            ProcedureComponent procedures = GetProcedures(patient);
            return waiting && patient.CanBeControlled() && patient.m_state.m_medicalCondition != null
                && !procedures.IsBusy() && !procedures.HasAnyPlannedProcedures();
        }

        private static bool IsDiagnosed(BehaviorPatient patient)
        {
            MedicalCondition condition = patient.m_state.m_medicalCondition;
            return condition != null && !patient.CanBeDiagnosedByPlayer();
        }

        // Mismo criterio que BehaviorPatient.ScheduleExamination(int)
        private static bool IsExpertMode(BehaviorPatient patient)
        {
            HospitalPersistentData h = Hospital.Instance.m_state;
            return SymptomsPanelController.DLCHardCoreModeCheck(
                h.m_diagnosePercentageAll, h.m_diagnosePercentageControlled,
                patient.GetControlMode() == PatientControlMode.PlayerControl,
                patient.m_state.m_doctor);
        }

        private static FakeMap<GameDBExamination, ProcedureSceneAvailability> GetExaminations(BehaviorPatient patient)
        {
            return GetProcedures(patient).UpdateAllExaminationsForMedicalCondition(
                patient.m_state.m_medicalCondition, -1, IsExpertMode(patient));
        }

        private static bool CanOrder(BehaviorPatient patient, GameDBExamination exam,
            ProcedureSceneAvailability availability)
        {
            // La lista del juego puede conservar pruebas ya terminadas
            return !GetProcedures(patient).m_state.m_procedureQueue.HasFinishedExamination(exam)
                && (availability & ProcedureSceneAvailability.UNKNOWN) == 0
                && ProcedureScene.IsProcedureAvailable(availability);
        }

        // La misma lista que usa BehaviorPatient.ScheduleTreatment(int)
        private static FakeMap<GameDBTreatment, ProcedureSceneAvailability> GetTreatments(BehaviorPatient patient)
        {
            return GetProcedures(patient).GetAllTreatmentsForMedicalCondition(
                patient.m_state.m_medicalCondition, TreatmentPlanningMode.ALL_SYMPTOMS);
        }

        /// <summary>Motivo por el que el agente no puede pedir el tratamiento; null si puede.</summary>
        private static string WhyNotOrder(BehaviorPatient patient, GameDBTreatment treatment,
            ProcedureSceneAvailability availability)
        {
            return WhyNotOrder(treatment, availability,
                patient.GetComponent<HospitalizationComponent>().IsHospitalized());
        }

        private static string WhyNotOrder(GameDBTreatment treatment, ProcedureSceneAvailability availability,
            bool hospitalized)
        {
            return WhyPlayerDecides(treatment, hospitalized) ?? WhyUnavailable(availability);
        }

        /// <summary>Motivo por el que el tratamiento lo decide el jugador; null si puede el agente.</summary>
        private static string WhyPlayerDecides(GameDBTreatment treatment, bool hospitalized)
        {
            // Ingresos y cirugías quedan siempre en manos del jugador. Los demás tipos se pueden pedir,
            // también NONE: algunos procedimientos del juego no declaran su tipo (p. ej. TRT_BURN_MANAGEMENT)
            if (treatment.TreatmentType == TreatmentType.SURGERY) return "es una cirugía, la decides tú";
            if (treatment.TreatmentType == TreatmentType.HOSPITALIZATION) return "es un ingreso, lo decides tú";
            // Sin ingreso, el juego lo aceptaría y dejaría al paciente bloqueado
            if ((object)treatment.HospitalizationTreatmentRef != null && !hospitalized)
                return "necesita estar ingresado, lo decides tú";
            return null;
        }

        /// <summary>Traduce el motivo del juego; null si está disponible.</summary>
        private static string WhyUnavailable(ProcedureSceneAvailability a)
        {
            if ((a & ProcedureSceneAvailability.UNKNOWN) != 0) return "el juego aún no sabe si está disponible";
            if (ProcedureScene.IsProcedureAvailable(a)) return null;
            if ((a & ProcedureSceneAvailability.NO_ROOM) != 0) return "no hay una sala adecuada";
            if ((a & (ProcedureSceneAvailability.DOCTOR_CAN_NOT_PRESCRIBE
                    | ProcedureSceneAvailability.STAFF_NOT_QUALIFIED)) != 0)
                return "el personal que lo atiende no tiene la especialidad necesaria";
            if ((a & (ProcedureSceneAvailability.NOT_PRESCRIBABLE_DEPARTMENT
                    | ProcedureSceneAvailability.NOT_AVAILABLE_DEPARTMENT)) != 0)
                return "no se puede en su departamento, prueba a trasladarlo";
            if ((a & ProcedureSceneAvailability.STAFF_UNAVAILABLE_NIGHT) != 0) return "no hay personal de noche";
            if ((a & ProcedureSceneAvailability.STAFF_UNAVAILABLE_LAB) != 0) return "no hay personal de laboratorio";
            if ((a & ProcedureSceneAvailability.STAFF_UNAVAILABLE) != 0) return "no hay personal disponible";
            if ((a & ProcedureSceneAvailability.EQUIPMENT_UNAVAILABLE) != 0) return "falta el equipo necesario";
            if ((a & ProcedureSceneAvailability.NO_FREE_BED) != 0) return "no hay camas libres";
            if ((a & ProcedureSceneAvailability.PATIENT_CAN_NOT_TALK) != 0) return "el paciente no puede hablar";
            return "el juego no lo permite ahora (" + a + ")";
        }

        // Síntoma con los tratamientos que servirían y por qué no se puede pedir cada uno
        private static string DescribeUntreated(BehaviorPatient patient, Symptom s)
        {
            FakeMap<GameDBTreatment, ProcedureSceneAvailability> treatments = GetTreatments(patient);
            List<string> options = new List<string>();
            foreach (DatabaseEntryRef<GameDBTreatment> r in s.m_symptom.Entry.Treatments) {
                if (r.Entry == null) continue;
                string why = "no aparece en su ficha";
                for (int i = 0; i < treatments.Count; i++) {
                    if (treatments.KeyAt(i) == r.Entry)
                        why = WhyNotOrder(patient, r.Entry, treatments.ValueAt(i)) ?? "ya está disponible";
                }
                options.Add(NameOf(r.Entry) + ": " + why);
            }
            return NameOf(s.m_symptom.Entry) + " (falta " + string.Join(", o ", options.ToArray()) + ")";
        }

        // Lo mismo que enseña la ficha: 0 si no quedan, el número, o -1 si quedan
        // pero el modo de juego oculta cuántos
        private static int CountHidden(BehaviorPatient patient)
        {
            int hidden = patient.m_state.m_medicalCondition.GetNumberOfHiddenSymptoms();
            HospitalPersistentData h = Hospital.Instance.m_state;
            bool numberIsSecret = SymptomsPanelController.DLCHardCoreModeCheck(
                h.m_hiddenSymptomNumberAll, h.m_hiddenSymptomNumberControlled,
                patient.GetControlMode() == PatientControlMode.PlayerControl,
                patient.m_state.m_doctor);
            return (hidden > 0 && numberIsSecret) ? -1 : hidden;
        }

        private static int CountDiagnosesUsing(List<GameDBMedicalCondition> diagnoses, GameDBExamination exam)
        {
            string id = IdOf(exam);
            int count = 0;
            foreach (GameDBMedicalCondition d in diagnoses) {
                if (d.Examinations == null) continue;
                foreach (DatabaseEntryRef<GameDBExamination> r in d.Examinations) {
                    if (r.Entry != null && IdOf(r.Entry) == id) { count++; break; }
                }
            }
            return count;
        }

        private static string DescribeWait(BehaviorPatient patient)
        {
            ProcedureComponent procedures = GetProcedures(patient);
            if (procedures.IsBusy()) return "tiene una prueba o un tratamiento en curso.";
            if (procedures.HasAnyPlannedProcedures()) return "tiene pruebas o tratamientos pendientes.";
            return "aún no le toca (estado del juego: " + patient.GetState() + ").";
        }

        private static string IdOf(DatabaseEntry entry)
        {
            return entry.DatabaseID.ToString();
        }

        private static string NameOf(DatabaseEntry entry)
        {
            return StringTable.GetInstance().GetLocalizedText(IdOf(entry));
        }

        private static uint GetEntityId(Entity entity)
        {
            return Convert.ToUInt32(ReflectionHelper.GetFieldValue(entity, "m_entityID"));
        }

        private static string GetEntityName(Entity entity)
        {
            object name = ReflectionHelper.GetFieldValue(entity, "m_name");
            string text = (name != null) ? name.ToString().Trim() : "";
            return text.StartsWith("Patient ") ? text.Substring(8) : text;
        }

        // ─── Estado, archivos y registro ──────────────────────────────────────

        private void SetPhase(Case c, Phase next)
        {
            c.phase = next;
            c.phaseStart = clock;
        }

        private void SetWorking(Case c)
        {
            SetPhase(c, Phase.WaitingTurn);
            c.status = Status.Working;
            c.note = "";
        }

        // Solo se registra cuando cambia
        private void SetNote(Case c, Status status, string note)
        {
            c.status = status;
            if (c.note == note) return;
            c.note = note;
            Log(c.name + ": " + note);
        }

        /// <summary>Deja de actuar con el paciente hasta que el jugador reabra su ficha.</summary>
        private void Park(Case c, string reason)
        {
            DeleteFiles(c);
            SetPhase(c, Phase.Parked);
            SetNote(c, Status.NeedsPlayer, reason);
        }

        private void UpdateStatusText()
        {
            if (!automatic && cases.Count == 0 && clock >= messageUntil) {
                statusText = "";
                return;
            }
            List<string> ready = new List<string>();
            List<string> needs = new List<string>();
            List<string> urgent = new List<string>();
            // Lo más grave primero; a igualdad, por orden de llegada
            for (int level = CodeBlue; level >= 0; level--) {
                foreach (Case c in cases) {
                    if (c.urgency != level) continue;
                    if (level > 0) urgent.Add(UrgentLine(c));
                    if (c.status == Status.NeedsPlayer || c.playerMustAct) needs.Add(c.name);
                    else if (c.status == Status.Ready && level == 0) ready.Add(c.name);
                }
            }
            string text = "AGENTE MÉDICO   automático: " + (automatic ? "SÍ" : "NO") + " [F9]   pacientes: "
                + cases.Count + (cases.Count > 0 ? " [F11 soltar todos]" : "");
            for (int i = 0; i < urgent.Count && i < UrgentShown; i++) text += "\n" + Wrap(urgent[i], LineLength);
            if (urgent.Count > UrgentShown) text += "\ny " + (urgent.Count - UrgentShown) + " urgentes más";
            if (ready.Count > 0) text += "\nListos: " + ShortList(ready);
            if (needs.Count > 0) text += "\nTe necesitan: " + ShortList(needs);
            if (clock < messageUntil) text += "\n" + Wrap(message, LineLength);
            statusText = text;
        }

        // Parte el texto en líneas sin cortar palabras
        private static string Wrap(string text, int width)
        {
            StringBuilder result = new StringBuilder();
            int length = 0;
            foreach (string word in text.Split(' ')) {
                if (length > 0) {
                    bool fits = length + 1 + word.Length <= width;
                    result.Append(fits ? ' ' : '\n');
                    length = fits ? length + 1 : 0;
                }
                result.Append(word);
                length += word.Length;
            }
            return result.ToString();
        }

        private static string ShortList(List<string> names)
        {
            string text = string.Join(", ", names.GetRange(0, Math.Min(NamesShown, names.Count)).ToArray());
            return (names.Count > NamesShown) ? text + " y " + (names.Count - NamesShown) + " más" : text;
        }

        /// <summary>Abre doctor_agent.py sin ventana; él mismo se cierra al cerrarse el juego.</summary>
        private bool StartAgent()
        {
            // Ya lanzado: puede tardar un momento en dar señal
            if (agentProcess != null && !agentProcess.HasExited) return true;
            if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath)) {
                Log("doctor_agent.py no está abierto. Ábrelo y pulsa F9 otra vez.");
                return false;
            }
            try {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = pythonPath;
                info.Arguments = "\"" + scriptPath + "\" --parent " + Process.GetCurrentProcess().Id;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                agentProcess = Process.Start(info);
                Log("abriendo doctor_agent.py.");
                return true;
            } catch (Exception e) {
                Log("no se pudo abrir doctor_agent.py (" + e.Message + "). Ábrelo a mano y pulsa F9.");
                return false;
            }
        }

        // doctor_agent.py renueva este archivo cada pocos segundos
        private bool IsAgentAlive()
        {
            if (!File.Exists(alivePath)) return false;
            double age = (DateTime.UtcNow - File.GetLastWriteTimeUtc(alivePath)).TotalSeconds;
            return Math.Abs(age) < AliveSeconds;
        }

        private string CasePath(Case c)   { return Path.Combine(folder, "doctor_case_" + c.requestId + ".json"); }
        private string ActionPath(Case c) { return Path.Combine(folder, "doctor_action_" + c.requestId + ".json"); }

        private void DeleteFiles(Case c)
        {
            if (c.requestId.Length == 0) return;
            DeleteFile(CasePath(c));
            DeleteFile(ActionPath(c));
        }

        private void DeleteAllFiles()
        {
            foreach (string pattern in new string[] { "doctor_case*.json", "doctor_action*.json" })
                foreach (string file in Directory.GetFiles(folder, pattern)) DeleteFile(file);
        }

        private static void DeleteFile(string path)
        {
            try {
                if (File.Exists(path)) File.Delete(path);
            } catch (Exception e) {
                if (Plugin.Log != null) Plugin.Log.LogWarning("Agente médico: " + e.Message);
            }
        }

        private void Log(string text)
        {
            message = text;
            messageUntil = clock + MessageSeconds;
            WriteLog(text);
        }

        private void WriteLog(string text)
        {
            if (Plugin.Log != null) Plugin.Log.LogMessage("[Agente médico] " + text);
            try {
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + "\r\n");
            } catch { }
        }
    }
}
