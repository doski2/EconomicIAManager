# Game API Documentation - Project Hospital

## Core Classes for Economic Control

### `AmbulanceManager`
- **File**: `AmbulanceManager.cs`
- **Inherits from**: `Entity`

**Fields:**
- `AmbulanceManager sm_instance`
- `using GLib`
- `Ambulance ambulance`
- `return ambulance`
- `TileObject tileObject5`
- `int num`
- `int i`
- `TileObject tileObject`
- `return num`
- `return null`
- `TileObject tileObject3`
- `return ambulance2`
- `AmbulanceManagerPersistentData m_state`
- `int ROAD_X`
- `TileObject tileObject4`
- ... and 6 more

**Key Methods:**
- `IsAnyAmbulanceActive()`
- `Reset()`
- `IsAnyAmbulanceUnloading()`
- `GetAmbulanceCount()`
- `GetHelicopterCount()`
- `AddAmbulance()`
- `MakeAmbulancesCompatible()`
- `MakeCompatible()`
- `CreateEntityListSave()`
- `RemoveAmbulance()`
- `IsAnyAmbulanceOwned()`
- `IsParkingAt()`
- ... and 7 more

---

### `Behavior`
- **File**: `Behavior.cs`
- **Inherits from**: `Component`

**Fields:**
- `EmployeeComponent component`
- `using GLib`
- `int m_indexInSurgeries`
- `float EXHAUSTED_WALK_SPEED`
- `GameDBTweakableFloat entry`
- `return vector2i2`
- `Vector2i oppositeUseTile`
- `Vector2i position`
- `float NEED_CHECK_PERIOD`
- `float num`
- `return false`
- `return num`
- `return null`
- `PropComponent component`
- `return animationID`
- ... and 10 more

**Key Methods:**
- `GetInteractionOrientationSelf()`
- `GetInteractionOrientation()`
- `IsBehind()`
- `GetWorkplaceUseDirection()`

---

### `BehaviorDoctor`
- **File**: `BehaviorDoctor.cs`
- **Inherits from**: `Behavior`

**Fields:**
- `GameDBEmployeeRole entry5`
- `EmployeeComponent component`
- `bool flag`
- `using GLib`
- `int correctlyDiagnosed`
- `Vector2i randomFreePosition`
- `GameDBEmployeeRole entry2`
- `Room roomAt`
- `int misdiagnosed`
- `GameDBRoomType entry8`
- `EquipmentListRules equipmentListRules`
- `Room room`
- `int num`
- `int num2`
- `GameDBProcedure entry7`
- ... and 39 more

**Properties:**
- `CurrentPatient`

**Key Methods:**
- `UpdatePatientsDoctorModifier()`
- `UpdateFinishedProcedure()`
- `TakeBackPatients()`
- `UpdateStateIdle()`
- `CanLeaveClosedDepartment()`
- `UpdateFulfilingNeeds()`
- `UpdateStateFillingFreeTime()`
- `UpdateStateGoingHome()`
- `GetAveragePatientScore()`
- `UpdateStateFilingReports()`
- `AddPatientScore()`
- `IsInHomeRoom()`
- ... and 15 more

---

### `BehaviorLabSpecialist`
- **File**: `BehaviorLabSpecialist.cs`
- **Inherits from**: `Behavior`

**Fields:**
- `EmployeeComponent component`
- `bool flag`
- `using GLib`
- `Vector2i randomFreePosition`
- `GameDBRoomType entry3`
- `Room roomAt`
- `int points`
- `EquipmentListRules equipmentListRules`
- `Room room`
- `int num`
- `BehaviorLabSpecialistData m_state`
- `float num`
- `Vector2f defaultUsePosition`
- `TileObject tileObject`
- `return false`
- ... and 24 more

**Properties:**
- `CurrentPatient`

**Key Methods:**
- `SetProcedureTime()`
- `UpdateStateTakingSample()`
- `GoToWorkplace()`
- `UpdateStateGoingToStoreSampleFromPatient()`
- `UpdateStateGoingForSampleFromHospitalizedPatient()`
- `UpdateStateFulfillingNeeds()`
- `UpdateStateSampleFromPatientStored()`
- `UpdateFinishedProcedure()`
- `SelectNextLabProcedureStep()`
- `UpdateStateIdle()`
- `UpdateStateProcessingSampleFromPatient()`
- `UpdateStateFillingFreeTime()`
- ... and 21 more

---

### `BehaviorNurse`
- **File**: `BehaviorNurse.cs`
- **Inherits from**: `Behavior`

**Fields:**
- `Vector2i currentTile2`
- `EmployeeComponent component`
- `Vector2i destinationTile`
- `GameDBProcedure entry8`
- `bool flag`
- `Room room4`
- `using GLib`
- `Vector2i randomFreePosition`
- `GameDBEmployeeRole entry2`
- `Room roomAt`
- `EquipmentListRules equipmentListRules`
- `Room room`
- `GameDBProcedure entry7`
- `Room entity3`
- `GameDBProcedure entry4`
- ... and 30 more

**Properties:**
- `CurrentPatient`

**Key Methods:**
- `UpdateOverridenReturningStretcher()`
- `GoToWorkplace()`
- `UpdateStateDeliveringFood()`
- `UpdateStateFulfillingNeeds()`
- `UpdateFinishedProcedure()`
- `UpdateStateIdle()`
- `CanLeaveClosedDepartment()`
- `UpdateStatePatientCheckUp()`
- `UpdateStateFillingFreeTime()`
- `UpdateStateGoingHome()`
- `IsPushingStretcher()`
- `IsInHomeRoom()`
- ... and 15 more

---

### `BehaviorPatient`
- **File**: `BehaviorPatient.cs`
- **Inherits from**: `Behavior`

**Fields:**
- `string key`
- `GameDBMedicalCondition randomValue`
- `EmployeeComponent component`
- `using GLib`
- `Vector2f vector2f2`
- `int points`
- `GameDBSymptom entry`
- `string text`
- `int num`
- `Vector2f vector2f3`
- `return vector2i2`
- `int i`
- `ProcedureSceneAvailability procedureAvailabilty`
- `float num`
- `AccessRights accessRights`
- ... and 128 more

**Key Methods:**
- `CancelPlannedTreatment()`
- `GoToWaitingRoom()`
- `ReleaseWatchingNurse()`
- `HasCriticalSurgeryPlanned()`
- `CountTreatedPatient()`
- `UpdateStateFulfillingNeeds()`
- `Die()`
- `UpdateStateGoingToWaitingRoom()`
- `TryToSit()`
- `ReportMissingWaitingRoom()`
- `CheckHospitalization()`
- `UpdateStateGoingToReceptionist()`
- ... and 138 more

---

### `Budget`
- **File**: `Budget.cs`

**Fields:**
- `int m_totalMoneySpend`
- `return true`
- `return false`
- `int m_loan`
- `int LOAN_STEP`
- `int MAX_LOAN`
- `int m_currentBalance`

**Key Methods:**
- `DecreaseLoan()`
- `IncreaseLoan()`
- `AllowsBuilding()`

---

### `CurrentHospitalStatus`
- **File**: `CurrentHospitalStatus.cs`

**Fields:**
- `int m_visitorsWaitingForGiftShop`
- `bool m_hadAnyActiveCharactersThisFrame`
- `int m_patientsWaitingForPharmacy`
- `int m_patientsWaitingForPharmacyLastFrame`

**Key Methods:**
- `Reset()`

---

### `DailyStatistics`
- **File**: `DailyStatistics.cs`

**Fields:**
- `int m_sentToOtherDepartment`
- `int m_expensesAmbulance`
- `int m_reputationModifierBudget`
- `int m_profit`
- `int m_incomeEvents`
- `int m_reputationModifierPatients`
- `int m_incorrectlyDiagnosedPatients`
- `int m_deadPatients`
- `int m_hospitalizationReleased`
- `int m_treatedPatients`
- `int m_incomeFood`
- `float m_averageSatisfactionStaff`
- `int m_expensesBuilding`
- `int m_untreatedPatients`
- `int m_controlledDoctorPatients`
- ... and 39 more

**Key Methods:**
- `ToStringNoBudget()`
- `Calculate()`
- `ValueToPluses()`
- `MergeFrom()`
- `ToStringShort()`

---

### `DayTime`
- **File**: `DayTime.cs`
- **Inherits from**: `Entity`

**Fields:**
- `bool onlyStart`
- `bool flag`
- `using GLib`
- `float val2`
- `DayTime sm_instance`
- `double num`
- `int num3`
- `double currentTimeHours`
- `double m_fastForwardTime`
- `float num`
- `double SECONDS_TO_HOURS`
- `float num2`
- `float val`
- `return false`
- `DayTimePersistentData m_persistentData`
- ... and 8 more

**Key Methods:**
- `IsOpenForPatients()`
- `Reset()`
- `MultiUpdate()`
- `RealTimeSecondsToIngameTimeHours()`
- `InitInstance()`
- `SkipUntilMorning()`
- `GetDay()`
- `GetShift()`
- `ResetNewDay()`
- `IsRaining()`
- `WillAutosave()`
- `SetFastForwardTime()`
- ... and 14 more

---

### `DayTimePersistentData`
- **File**: `DayTimePersistentData.cs`

**Fields:**
- `bool m_isNewDay`
- `int m_lastAutosaveHour`
- `int m_day`
- `float m_rainDuration`
- `double m_currentTimeHours`
- `float m_rainStartHour`

---

### `Department`
- **File**: `Department.cs`
- **Inherits from**: `Entity`

**Fields:**
- `GameDBEmployeeRole entry5`
- `string key`
- `EmployeeComponent component`
- `EmployeeComponent component3`
- `DepartmentPersistentData departmentPersistentData17`
- `GameDBEmployeeRole entry7`
- `bool m_criticalObservationPatientsCACHED`
- `using GLib`
- `return dailyStatistics`
- `GameDBRoomType entry4`
- `DepartmentPersistentData m_departmentPersistentData`
- `string text`
- `GameDBSkill entry10`
- `int num`
- `int num2`
- ... and 133 more

**Key Methods:**
- `GetHighestForcedSurgeryPriority()`
- `SetClosed()`
- `CheckBrokenRooms()`
- `GetColorForCategory()`
- `HasHospitalizationStaff()`
- `RemoveCharacter()`
- `GetActiveDeadPatientCount()`
- `HasWorkingRoom()`
- `GetIdleInpatientDoctors()`
- `GetPreviousStatistics()`
- `Pay()`
- `GetOutpatientRoomCount()`
- ... and 67 more

---

### `DepartmentPersistentData`
- **File**: `DepartmentPersistentData.cs`

**Fields:**
- `int m_waitingPatientCount`
- `bool m_closed`
- `bool m_locked`
- `bool m_fullPharmacyReported`
- `int m_createdDepartmentDoctors`
- `int m_surgeries`
- `using GLib`
- `bool m_hospitalizationLocked`
- `bool m_roomsValid`
- `bool m_acceptsInpatients`
- `int m_thresholdOfCertainty`
- `DailyStatistics m_todaysStatistics`
- `DepartmentValidity m_departmentValidity`
- `bool m_acceptsOutpatients`
- `bool m_notEnoughStretchersReported`
- ... and 2 more

**Key Methods:**
- `FillDressCodeColors()`

---

### `EmployeeComponent`
- **File**: `EmployeeComponent.cs`
- **Inherits from**: `GLib.Component`

**Fields:**
- `EmployeeComponent component`
- `bool addToOverallLevel`
- `Shift shift`
- `bool flag`
- `using GLib`
- `Room roomAt`
- `return centerObjectAt`
- `string titleLocID`
- `int num`
- `int num2`
- `EmployeeComponentPersistentData m_state`
- `TileObject workspaceObject`
- `bool revertToDefaultClothes`
- `int value`
- `float num5`
- ... and 32 more

**Key Methods:**
- `ShouldStartCommuting()`
- `SwitchDepartment()`
- `HasRole()`
- `ResetWorkspace()`
- `GetReservationText()`
- `GetAnyApplicableSkillLevel()`
- `HasAnySkill()`
- `HasWorkspaceForRole()`
- `FindWorkplace()`
- `GetWorkChair()`
- `GetTrainingHours()`
- `HasSkill()`
- ... and 51 more

---

### `GameDBDepartment`
- **File**: `GameDBDepartment.cs`
- **Inherits from**: `DatabaseEntry`

**Fields:**
- `string text3`
- `return true`
- `using GLib`
- `using Lopital`
- `private set`
- `using UnityEngine`
- `return num`
- `string text`
- `string text2`
- `return false`
- `int num`
- `return null`

**Properties:**
- `DiagnosisRoleIcon`
- `TechnologistNameOverride`
- `ForcedMobilityHDU`
- `IconID`
- `MinSurgeonsDay`
- `Hidden`
- `MinDoctorLevel`
- `NoClinic`
- `NoVisitors`
- `HospitalizationWithoutSurgeons`
- `PrestigeModifierDead`
- `MinSurgeryNurseDay`
- ... and 28 more

**Key Methods:**
- `GetOccurrenceRate()`
- `UpdateDiagnoses()`
- `CanHaveAnyRoom()`
- `GetWardForTags()`
- `AllowsRoom()`

---

### `GameDBTweakableInt`
- **File**: `GameDBTweakableInt.cs`
- **Inherits from**: `DatabaseEntry`

**Fields:**
- `private set`

**Properties:**
- `Value`

---

### `HiringManager`
- **File**: `HiringManager.cs`

**Fields:**
- `Entity entity13`
- `EmployeeComponent component`
- `using GLib`
- `Entity entity7`
- `Entity entity3`
- `Entity entity9`
- `int num`
- `Entity entity5`
- `Shift m_shift`
- `Entity entity19`
- `Entity entity15`
- `Entity entity6`
- `Entity entity12`
- `Entity entity11`
- `Entity entity8`
- ... and 18 more

**Properties:**
- `HiredCharacter`

**Key Methods:**
- `GenerateAvailableCharacters()`
- `GenerateAllAvailableCharacters()`
- `Reset()`
- `OnDayStart()`
- `Hire()`
- `CreateEntityListSave()`
- `Load()`
- `DestroyAvailableCharacters()`

---

### `Hospital`
- **File**: `Hospital.cs`
- **Inherits from**: `Entity`

**Fields:**
- `int num10`
- `DailyStatistics computedStatistics`
- `int value3`
- `EmployeeComponent component`
- `bool flag`
- `using GLib`
- `int num3`
- `int num`
- `int num2`
- `float value`
- `int i`
- `int num7`
- `float num5`
- `Floor floor`
- `Entity janitorManager`
- ... and 47 more

**Key Methods:**
- `CheckCompleteHospitalization()`
- `HasDepartment()`
- `OnHospitalCloseForDayShift()`
- `CreateNew()`
- `HasEmergencyNightClinic()`
- `CountJanitors()`
- `GetPreviousStatistics()`
- `IsDepartmentSelected()`
- `GetEventReputationModifier()`
- `GetJanitorManager()`
- `CheckFunctionalHospitalization()`
- `CheckDepartmentJanitorBoss()`
- ... and 66 more

---

### `HospitalConfiguration`
- **File**: `HospitalConfiguration.cs`

**Fields:**
- `bool m_unlockAll`
- `bool m_freeBuilding`
- `bool m_deathEnabled`

---

### `HospitalPersistentData`
- **File**: `HospitalPersistentData.cs`

**Fields:**
- `bool m_pulsingHiddenSymptomControlled`
- `using GLib`
- `bool m_internalMedicinePopUpShowed`
- `int m_hardCoreModelevel`
- `float m_noPathPopupTimeCounter`
- `Budget m_budget`
- `bool m_openForPatients`
- `bool m_noPathPopupReported`
- `bool m_hiddenSymptomNumberControlled`
- `Direction m_rotation`
- `HospitalConfiguration m_hospitalConfiguration`
- `bool m_diagnosePercentageControlled`
- `bool m_hiddenSymptomNumberAll`
- `bool m_openForPatientsNight`
- `bool m_pulsingHiddenSymptomAll`
- ... and 6 more

---

### `InsuranceManager`
- **File**: `InsuranceManager.cs`
- **Inherits from**: `Entity`

**Fields:**
- `return insuranceCompany`
- `bool flag`
- `using GLib`
- `int DEBUG_mobileDiagnosesToday`
- `int num`
- `int i`
- `int value`
- `InsuranceManagerPersistentData m_state`
- `return false`
- `return num`
- `return null`
- `InsuranceCompany insuranceCompany2`
- `int DEBUG_immobileDiagnosesToday`
- `Entity entity`
- `return true`
- ... and 5 more

**Key Methods:**
- `GetInsuranceCompany()`
- `UnContractInsuranceCompanies()`
- `Reset()`
- `SpawnPatients()`
- `HideInsuranceCompany()`
- `CalculatePatientCounts()`
- `ContractInsuranceCompany()`
- `UnlockRoom()`
- `UpdateInsuranceCompanyRequirementsAndObjectives()`
- `GetSpawnedPatientCount()`
- `CheckAbandonecPatients()`
- `ContractInsuranceCompanies()`
- ... and 18 more

---

### `StringTable`
- **File**: `StringTable.cs`

**Fields:**
- `StringTableLanguage stringTableLanguage`
- `string m_languageCode`
- `using UnityEngine`
- `string text`
- `return text`
- `StringTable sm_instance`

**Key Methods:**
- `GetInstance()`
- `SwitchLanguage()`
- `LoadLanguages()`
- `GetCurrentLanguage()`
- `GetLocalizedText()`

---
