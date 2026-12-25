# -*- coding: utf-8 -*-
"""Tests de doctor_agent.py. Ejecutar con: python -m pytest test_doctor_agent.py -v"""
import json
import os
import subprocess
import sys

from doctor_agent import build_action, clear_alive, decide, process_pending, process_running, signal_alive


def exam(id_, covers=0, discomfort=0, cost=10):
    return {"id": id_, "name": id_, "covers": covers, "discomfort": discomfort, "cost": cost}


def make_case(*exams):
    return {"request_id": "r1", "patient": "Ana", "symptoms": [],
            "possible_diagnoses": [{"id": "D1"}, {"id": "D2"}], "examinations": list(exams),
            "hidden_symptoms": 2}


def test_interview_goes_first():
    assert decide(make_case(exam("EXM_A", covers=2), exam("EXM_INTERVIEW")))[1] == "EXM_INTERVIEW"


def test_prefers_coverage_then_discomfort_then_cost():
    assert decide(make_case(exam("A", 1), exam("B", 2, 3, 99)))[1] == "B"
    assert decide(make_case(exam("A", 2, 2, 1), exam("B", 2, 1, 99)))[1] == "B"
    assert decide(make_case(exam("A", 2, 1, 50), exam("B", 2, 1, 20)))[1] == "B"


def test_no_exams_no_action():
    assert build_action(make_case()) is None


def test_reason_has_no_characters_that_need_escaping():
    e = exam("A", 1)
    e["name"] = 'Prueba "X" \\ Y'
    reason = build_action(make_case(e))["reason"]
    assert '"' not in reason and "\\" not in reason


def write_case(folder, request_id, *exams):
    case = make_case(*exams)
    case["request_id"] = request_id
    (folder / "doctor_case_{}.json".format(request_id)).write_text(json.dumps(case), encoding="utf-8")


def test_several_patients_are_answered_separately_and_once(tmp_path):
    write_case(tmp_path, "r1", exam("A", 1))
    write_case(tmp_path, "r2", exam("B", 1))
    answered = process_pending(str(tmp_path), set())
    assert answered == {"r1", "r2"}
    for request_id, target in (("r1", "A"), ("r2", "B")):
        action = tmp_path / "doctor_action_{}.json".format(request_id)
        data = json.loads(action.read_text(encoding="utf-8"))
        assert (data["request_id"], data["target_id"]) == (request_id, target)
        action.unlink()
    assert process_pending(str(tmp_path), answered) == {"r1", "r2"}
    assert not list(tmp_path.glob("doctor_action_*"))


def test_withdrawn_cases_are_forgotten(tmp_path):
    assert process_pending(str(tmp_path), {"r1"}) == set()


def test_partial_case_does_not_block_the_others(tmp_path):
    (tmp_path / "doctor_case_bad.json").write_text('{"request', encoding="utf-8")
    write_case(tmp_path, "r2", exam("B", 1))
    assert process_pending(str(tmp_path), set()) == {"r2"}


def test_alive_signal_is_created_and_cleared(tmp_path):
    folder = str(tmp_path)
    signal_alive(folder)
    assert (tmp_path / "doctor_agent_alive.txt").exists()
    clear_alive(folder)
    clear_alive(folder)  # repetirlo no debe fallar
    assert not (tmp_path / "doctor_agent_alive.txt").exists()


def treatment(id_, hazard=0, discomfort=0, cost=10):
    return {"id": id_, "name": id_, "hazard": hazard, "discomfort": discomfort, "cost": cost}


def test_diagnosed_patient_gets_most_urgent_treatment():
    case = make_case(exam("A", 1))
    case.update(diagnosed=True, hidden_symptoms=0, treatments=[treatment("T1", 1), treatment("T2", 3, 2, 99)])
    assert decide(case)[:2] == ("order_treatment", "T2")


def test_diagnosed_patient_without_treatments_gets_exam():
    case = make_case(exam("A", 1))
    case.update(diagnosed=True, treatments=[])
    assert decide(case)[:2] == ("order_exam", "A")


def test_never_treats_without_diagnosis():
    case = make_case(exam("A", 1))
    case.update(diagnosed=False, treatments=[treatment("T1", 3)])
    assert decide(case)[0] == "order_exam"


def test_hidden_symptoms_are_searched_before_mild_treatment():
    case = make_case(exam("A", 1))
    case.update(diagnosed=True, treatments=[treatment("T1", 3)])
    assert decide(case)[:2] == ("order_exam", "A")


def test_dangerous_symptom_is_treated_before_searching():
    case = make_case(exam("A", 1))
    case.update(diagnosed=True, treatments=[treatment("T1", 4)])
    assert decide(case)[:2] == ("order_treatment", "T1")


def test_secret_hidden_count_still_means_keep_searching():
    case = make_case(exam("A", 1))
    case["hidden_symptoms"] = -1
    assert decide(case)[:2] == ("order_exam", "A")


def test_no_more_exams_when_nothing_is_hidden():
    case = make_case(exam("A", 1))
    case["hidden_symptoms"] = 0
    assert decide(case) is None


def test_process_running_detects_open_and_closed_processes():
    assert process_running(os.getpid())
    child = subprocess.Popen([sys.executable, "-c", "pass"])
    child.wait()
    assert not process_running(child.pid)
