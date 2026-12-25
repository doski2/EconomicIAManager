# -*- coding: utf-8 -*-
import tkinter as tk
from tkinter import ttk
import json
import os
import sys

# Importar el AI_Analyzer local (EconomicIAManager/) - v1.9.5
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from AI_Analyzer import HospitalAnalyzer, generate_dashboard_report, is_department_inactive, get_thresholds

VERSION = "1.9.5"

# JSON path: prefer environment variable so each user can override without editing source
JSON_PATH = os.environ.get(
    "PROJ_HOSPITAL_JSON",
    "C:/Program Files (x86)/Steam/steamapps/common/Project Hospital/hospital_state.json"
)


def load_state(path):
    """Leer el JSON del mod (utf-8-sig acepta archivos con o sin BOM)."""
    with open(path, "r", encoding="utf-8-sig") as f:
        return json.load(f)


class HospitalDashboard:
    def __init__(self, root):
        self.root = root
        self.root.title("Project Hospital - IA Economica v{}".format(VERSION))
        self.root.geometry("1400x950")
        self.root.configure(bg="#1e1e1e")
        self.analyzer = HospitalAnalyzer()

        style = ttk.Style()
        style.theme_use("clam")
        style.configure("Treeview", background="#2d2d2d", foreground="white", fieldbackground="#2d2d2d", borderwidth=0)
        style.configure("Treeview.Heading", background="#3d3d3d", foreground="white", relief="flat")

        # Header
        self.header = tk.Label(root, text="DASHBOARD ECONOMICO v{} - INTELIGENCIA HOSPITALARIA".format(VERSION),
                               font=("Arial", 16, "bold"), fg="#ffffff", bg="#1e1e1e")
        self.header.pack(pady=5)

        # Top metrics
        self.top_frame = tk.Frame(root, bg="#1e1e1e")
        self.top_frame.pack(pady=5)

        self.val_game_time = tk.Label(self.top_frame, text="00:00", font=("Arial", 25, "bold"),
                                      fg="#3d9df3", bg="#1e1e1e")
        self.val_game_time.pack(side=tk.LEFT, padx=20)

        self.val_bal = tk.Label(self.top_frame, text="", font=("Arial", 18, "bold"),
                                fg="#28a745", bg="#1e1e1e")
        self.val_bal.pack(side=tk.LEFT, padx=20)

        # Pharmacy indicator (v1.9.6)
        self.val_pharmacy = tk.Label(self.top_frame, text="Farmacia: 0 esperando",
                                     font=("Arial", 13, "bold"), fg="#00e5b0", bg="#1e1e1e")
        self.val_pharmacy.pack(side=tk.LEFT, padx=20)

        self.separator1 = tk.Label(root, text="", bg="#1e1e1e")
        self.separator1.pack()

        # Department table (v1.9.5: DocsD, DocsN breakdown)
        columns = ("Depto", "Pac", "Dia", "DocsD", "Noche", "DocsN", "Ratio", "Espera", "Ingresos", "Trat", "Fugas", "Satis")
        self.tree = ttk.Treeview(root, columns=columns, show="headings", height=10)

        for col in columns:
            self.tree.heading(col, text=col)
            self.tree.column(col, width=85, anchor="center")
        self.tree.column("Depto", width=130, anchor="w")

        self.tree.pack(pady=5, padx=20, fill=tk.BOTH, expand=True)

        # AI recommendations panel
        self.rec_frame = tk.LabelFrame(root, text="RECOMENDACIONES IA (v{})".format(VERSION),
                                       font=("Arial", 10, "bold"),
                                       bg="#2d2d2d", fg="white", relief=tk.SUNKEN)
        self.rec_frame.pack(pady=5, padx=20, fill=tk.BOTH, expand=True)

        self.rec_text = tk.Text(self.rec_frame, height=10, bg="#1e1e1e", fg="#ffffff",
                                font=("Courier", 9), relief=tk.FLAT, wrap=tk.WORD)
        self.rec_text.pack(padx=10, pady=10, fill=tk.BOTH, expand=True)
        self.rec_text.config(state=tk.DISABLED)

        # Status bar
        self.status_bar = tk.Label(root, text="Iniciando v{}...".format(VERSION), bd=1, relief=tk.SUNKEN,
                                   anchor=tk.W, bg="#333333", fg="white")
        self.status_bar.pack(side=tk.BOTTOM, fill=tk.X)

        self.update_data()

    def update_data(self):
        if not os.path.exists(JSON_PATH):
            self.status_bar.config(text="Esperando datos del mod en: {}".format(JSON_PATH))
            self.root.after(3000, self.update_data)
            return

        try:
            if os.path.getsize(JSON_PATH) == 0:
                self.root.after(2000, self.update_data)
                return

            try:
                data = load_state(JSON_PATH)
            except json.JSONDecodeError as e:
                # Escritura a medias o JSON inválido: avisar y reintentar en 500 ms
                self.status_bar.config(text="JSON no valido, reintentando: {}".format(e))
                self.root.after(500, self.update_data)
                return

            # Top metrics
            self.val_game_time.config(text=data.get("game_time", "00:00"))
            balance = data.get("hospital_balance", 0)
            color = "#28a745" if balance > 0 else "#ff6b6b"
            self.val_bal.config(text="${:,}".format(balance), fg=color)

            pharm_wait = data.get("pharmacy_waiting", 0)
            pharm_color = "#ff6b6b" if pharm_wait > 5 else ("#ffaa00" if pharm_wait > 0 else "#00e5b0")
            self.val_pharmacy.config(text="Farmacia: {} esperando".format(pharm_wait), fg=pharm_color)

            # Department table
            for item in self.tree.get_children():
                self.tree.delete(item)

            thresholds = get_thresholds(data)
            abandon_threshold = thresholds["wait_time_high"]

            ADMIN_KEYWORDS = ["administrativo", "administraci"]

            for d in data.get("departments", []):
                dept_name = d.get("name", "?")
                income    = d.get("income_today", 0)
                treated   = d.get("treated_today", 0)
                patients  = d.get("patients", 0)
                waiting   = d.get("waiting_patients", 0)

                is_inactive = is_department_inactive(d)

                wait     = d.get("max_wait_time", 0.0)
                untreated = d.get("untreated_today", 0)
                satis    = d.get("satisfaction_today", 0.0) * 100
                staff_day   = d.get("staff_day", 0)
                staff_night = d.get("staff_night", 0)
                docs_day    = d.get("doctors_day", 0)
                docs_night  = d.get("doctors_night", 0)

                name_lower  = dept_name.lower()
                is_admin    = any(k in name_lower for k in ADMIN_KEYWORDS)
                display_name = "Admin/Farm." if is_admin else dept_name

                tag = "inactive"
                if not is_inactive:
                    if wait > abandon_threshold or d.get("status") == "CRITICAL_WAIT":
                        tag = "critical"
                    elif untreated > 0:
                        tag = "warning"
                    elif is_admin and (income > 0 or waiting > 0):
                        tag = "pharmacy"
                    else:
                        tag = "normal"

                self.tree.insert("", tk.END, values=(
                    display_name, patients, staff_day, docs_day, staff_night, docs_night,
                    "{:.2f}".format(d.get("ratio", 0.0)),
                    "{:.1f}h".format(wait),
                    "${:,.0f}".format(income),
                    treated, untreated,
                    "{:.0f}%".format(satis)
                ), tags=(tag,))

            self.tree.tag_configure("inactive",  background="#252525", foreground="#555555")
            self.tree.tag_configure("critical",  background="#cc0000", foreground="white")
            self.tree.tag_configure("warning",   background="#554400", foreground="white")
            self.tree.tag_configure("pharmacy",  background="#1a4a3a", foreground="#00e5b0")
            self.tree.tag_configure("normal",    background="#2d2d2d", foreground="white")

            self.update_recommendations(data)
            self.status_bar.config(text="OK v{} - IA analizando hospital...".format(VERSION))

        except Exception as e:
            self.status_bar.config(text="Error: " + str(e))

        self.root.after(3000, self.update_data)

    def update_recommendations(self, data):
        """Update recommendations panel with critical, high and medium issues."""
        try:
            report = generate_dashboard_report(self.analyzer, data)

            rec_text = self.rec_text
            rec_text.config(state=tk.NORMAL)
            rec_text.delete(1.0, tk.END)

            critical_count = report.get("critical_count", 0)
            high_count     = report.get("high_count", 0)
            medium_count   = report.get("medium_count", 0)

            summary = ""
            if critical_count > 0:
                summary  = "[CRITICO] {} problemas criticos detectados\n".format(critical_count)
            if high_count > 0:
                summary += "[ALTO]    {} problemas de alta prioridad\n".format(high_count)
            if medium_count > 0:
                summary += "[MEDIO]   {} avisos de prioridad media\n".format(medium_count)

            if summary:
                rec_text.insert(tk.END, summary + "\n")

            # Critical issues
            critical_issues = report.get("critical_issues", [])
            if critical_issues:
                rec_text.insert(tk.END, "\nCRITICO:\n")
                for issue in critical_issues[:3]:
                    rec_text.insert(tk.END, "* [{}] {}\n  -> {}\n\n".format(
                        issue.get("dept", "?"),
                        issue.get("msg", ""),
                        issue.get("action", "")
                    ))

            # High issues
            high_issues = report.get("high_issues", [])
            if high_issues:
                rec_text.insert(tk.END, "ALTO:\n")
                for issue in high_issues[:3]:
                    rec_text.insert(tk.END, "* [{}] {}\n  -> {}\n".format(
                        issue.get("dept", "?"),
                        issue.get("msg", ""),
                        issue.get("action", "")
                    ))

            # Medium issues
            medium_issues = report.get("medium_issues", [])
            if medium_issues:
                rec_text.insert(tk.END, "\nMEDIO:\n")
                for issue in medium_issues[:4]:
                    rec_text.insert(tk.END, "* [{}] {}\n".format(
                        issue.get("dept", "?"),
                        issue.get("msg", "")
                    ))

            trends = report.get("trends", [])
            if trends:
                rec_text.insert(tk.END, "\nTENDENCIA:\n")
                for t in trends[:2]:
                    rec_text.insert(tk.END, "* {}\n".format(t.get("msg", "")))

            if not critical_issues and not high_issues and not medium_issues and not trends:
                rec_text.insert(tk.END, "OK - Hospital en condiciones optimas")

            rec_text.config(state=tk.DISABLED)

        except Exception as e:
            rec_text = self.rec_text
            rec_text.config(state=tk.NORMAL)
            rec_text.delete(1.0, tk.END)
            rec_text.insert(tk.END, "Error al analizar: " + str(e))
            rec_text.config(state=tk.DISABLED)


if __name__ == "__main__":
    root = tk.Tk()
    app = HospitalDashboard(root)
    root.mainloop()
