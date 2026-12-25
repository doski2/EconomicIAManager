# -*- coding: utf-8 -*-
"""Agente médico de prueba: lee los casos que escribe el mod y elige una prueba o un tratamiento.

Uso: python doctor_agent.py   (con el juego abierto; Ctrl+C para salir)
El mod también lo abre solo con --parent PID, y entonces termina al cerrarse el juego.

decide() es lo único que habrá que cambiar para que decida un modelo de IA.
"""
import argparse
import ctypes
import json
import os
import sys
import time

GAME_DIR = os.environ.get(
    "PROJ_HOSPITAL_DIR",
    "C:/Program Files (x86)/Steam/steamapps/common/Project Hospital"
)
POLL_SECONDS = 0.5
HIGH_HAZARD = 4  # SymptomHazard.High en el juego
ALIVE_SECONDS = 2.0  # el mod da por cerrado el agente a los 10 s sin señal


def decide(case):
    """Decidir con reglas sencillas. Devuelve (acción, id, motivo) o None."""
    treatments = case.get("treatments", []) if case.get("diagnosed") else []
    exams = case.get("examinations", []) if case.get("hidden_symptoms", 0) != 0 else []
    if treatments:
        # Primero el síntoma más peligroso; a igualdad, menos molesto y más barato
        best = min(treatments, key=lambda t: (-t["hazard"], t["discomfort"], t["cost"], t["id"]))
        # Lo grave se trata ya; lo demás, después de buscar los síntomas ocultos
        if best["hazard"] >= HIGH_HAZARD or not exams:
            return "order_treatment", best["id"], "{} es el tratamiento más urgente".format(best["name"])
    if not exams:
        return None
    for exam in exams:
        if exam["id"] == "EXM_INTERVIEW":
            return "order_exam", exam["id"], "La entrevista es el primer paso"
    # La que sirve para más diagnósticos posibles; a igualdad, menos molesta y más barata
    best = min(exams, key=lambda e: (-e["covers"], e["discomfort"], e["cost"], e["id"]))
    if case.get("diagnosed"):
        return "order_exam", best["id"], "Quedan síntomas ocultos; {} puede descubrirlos".format(best["name"])
    return "order_exam", best["id"], "{} ayuda a distinguir {} de {} diagnósticos posibles".format(
        best["name"], best["covers"], len(case.get("possible_diagnoses", [])))


def build_action(case):
    decision = decide(case)
    if decision is None:
        return None
    action, target_id, reason = decision
    # El lector de JSON del mod no interpreta secuencias de escape
    reason = reason.replace("\\", "/").replace('"', "'").replace("\n", " ")
    return {"request_id": case["request_id"], "action": action,
            "target_id": target_id, "reason": reason}


def write_json_atomic(path, data):
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False)
    os.replace(tmp, path)


def process_running(pid):
    """Saber si sigue abierto un proceso de Windows."""
    synchronize, wait_timeout = 0x00100000, 0x102
    kernel32 = ctypes.WinDLL("kernel32")
    kernel32.OpenProcess.restype = ctypes.c_void_p
    kernel32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint32]
    kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
    handle = kernel32.OpenProcess(synchronize, False, pid)
    if not handle:
        return False
    try:
        return kernel32.WaitForSingleObject(handle, 0) == wait_timeout
    finally:
        kernel32.CloseHandle(handle)


def alive_path(folder):
    return os.path.join(folder, "doctor_agent_alive.txt")


def signal_alive(folder):
    """Avisar al mod de que el agente está abierto."""
    with open(alive_path(folder), "w", encoding="utf-8") as f:
        f.write(str(os.getpid()))


def clear_alive(folder):
    try:
        os.remove(alive_path(folder))
    except OSError:
        pass


def process_pending(folder, answered):
    """Responder a los casos nuevos. Devuelve los request_id ya respondidos que siguen pendientes."""
    pending = set()
    for name in sorted(os.listdir(folder)):
        if not (name.startswith("doctor_case_") and name.endswith(".json")):
            continue
        try:
            with open(os.path.join(folder, name), encoding="utf-8-sig") as f:
                case = json.load(f)
        except (OSError, ValueError):
            continue  # el mod lo ha borrado o se está escribiendo
        request_id = case["request_id"]
        pending.add(request_id)
        if request_id in answered:
            continue
        action = build_action(case)
        if action is not None:
            write_json_atomic(os.path.join(folder, "doctor_action_{}.json".format(request_id)), action)
            print("{}: {} ({})".format(case["patient"], action["target_id"], action["reason"]), flush=True)
    return pending


def main():
    parser = argparse.ArgumentParser(description="Agente médico para Project Hospital")
    parser.add_argument("--parent", type=int, help="terminar cuando se cierre este proceso")
    parent = parser.parse_args().parent
    # Un nombre con caracteres raros no debe cerrar el agente
    if sys.stdout is not None:
        sys.stdout.reconfigure(errors="replace")
    print("Agente médico en marcha. En el juego: F9 y abre la ficha de un paciente.", flush=True)
    answered = set()
    last_signal = None
    try:
        while True:
            now = time.monotonic()
            if last_signal is None or now - last_signal >= ALIVE_SECONDS:
                if parent is not None and not process_running(parent):
                    break
                signal_alive(GAME_DIR)
                last_signal = now
            answered = process_pending(GAME_DIR, answered)
            time.sleep(POLL_SECONDS)
    except KeyboardInterrupt:
        print("Agente detenido.")
    finally:
        clear_alive(GAME_DIR)


if __name__ == "__main__":
    main()
