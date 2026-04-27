import csv
import json
import tkinter as tk
import tkinter.font as tkfont
from datetime import date, datetime
from pathlib import Path
from tkinter import filedialog, messagebox, simpledialog, ttk

APP_TITLE = "Budget"
DEFAULT_COLUMNS = ["Post", "Udbyder", "Metode", "Beløb"]
EXPIRY_COLUMN = "Udløber"
METHOD_OPTIONS = ["Mastercard", "Betalingsservice", "PayPal", "Bankoverførsel"]
CUSTOM_METHOD_LABEL = "Andet"
DATA_FILE = Path("budget_data.json")
ICON_FILE = Path("app.ico")


def get_windows_ui_font(window):
    preferred = ("Segoe UI Variable Text", "Segoe UI")
    available = set(tkfont.families(window))
    for family in preferred:
        if family in available:
            return family
    return "TkDefaultFont"


def apply_app_icon(window):
    if not ICON_FILE.exists():
        return

    try:
        window.iconbitmap(default=str(ICON_FILE))
    except tk.TclError:
        pass


class DatePickerDialog(tk.Toplevel):
    def __init__(self, parent, initial_value=""):
        super().__init__(parent)
        self.title("Vælg udløbsdato")
        apply_app_icon(self)
        self.resizable(False, False)
        self.transient(parent)
        self.grab_set()
        self.result = None

        parsed_date = self._parse_date(initial_value) or date.today()

        frm = ttk.Frame(self, padding=12)
        frm.grid(sticky="nsew")

        ttk.Label(frm, text="Dag").grid(row=0, column=0, padx=(0, 8), sticky="w")
        ttk.Label(frm, text="Måned").grid(row=0, column=1, padx=(0, 8), sticky="w")
        ttk.Label(frm, text="År").grid(row=0, column=2, sticky="w")

        self.day_var = tk.IntVar(value=parsed_date.day)
        self.month_var = tk.IntVar(value=parsed_date.month)
        self.year_var = tk.IntVar(value=parsed_date.year)

        ttk.Spinbox(frm, from_=1, to=31, textvariable=self.day_var, width=6).grid(row=1, column=0, padx=(0, 8))
        ttk.Spinbox(frm, from_=1, to=12, textvariable=self.month_var, width=6).grid(row=1, column=1, padx=(0, 8))
        ttk.Spinbox(
            frm,
            from_=date.today().year - 20,
            to=date.today().year + 40,
            textvariable=self.year_var,
            width=8,
        ).grid(row=1, column=2)

        btns = ttk.Frame(frm)
        btns.grid(row=2, column=0, columnspan=3, sticky="e", pady=(10, 0))
        ttk.Button(btns, text="Vælg", command=self._on_choose).pack(side="left", padx=(0, 8))
        ttk.Button(btns, text="Annuller", command=self._on_cancel).pack(side="left")

        self.update_idletasks()
        x = parent.winfo_rootx() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_rooty() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"+{max(x, 40)}+{max(y, 40)}")

    @staticmethod
    def _parse_date(value):
        if not value:
            return None
        for fmt in ("%d-%m-%Y", "%Y-%m-%d"):
            try:
                return datetime.strptime(value, fmt).date()
            except ValueError:
                continue
        return None

    def _on_choose(self):
        try:
            picked = date(self.year_var.get(), self.month_var.get(), self.day_var.get())
        except ValueError:
            messagebox.showerror("Fejl", "Ugyldig dato.", parent=self)
            return
        self.result = picked.strftime("%d-%m-%Y")
        self.destroy()

    def _on_cancel(self):
        self.result = None
        self.destroy()


class BudgetItemDialog(tk.Toplevel):
    def __init__(self, parent, columns, initial_values=None):
        super().__init__(parent)
        self.title("Tilføj/rediger post")
        apply_app_icon(self)
        self.resizable(False, False)
        self.transient(parent)
        self.grab_set()

        self.result = None
        self.entries = {}
        self.entry_vars = {}
        self.method_choice_var = tk.StringVar()
        self.method_other_var = tk.StringVar()
        self.method_other_entry = None

        frm = ttk.Frame(self, padding=12)
        frm.grid(sticky="nsew")

        values = initial_values or {}

        for i, col in enumerate(columns):
            ttk.Label(frm, text=col + ":").grid(row=i, column=0, sticky="w", pady=4)

            if col == "Metode":
                method_frame = ttk.Frame(frm)
                method_frame.grid(row=i, column=1, sticky="ew", pady=4)

                method_value = values.get(col, METHOD_OPTIONS[0]).strip()
                if method_value in METHOD_OPTIONS:
                    self.method_choice_var.set(method_value)
                    self.method_other_var.set("")
                else:
                    self.method_choice_var.set(CUSTOM_METHOD_LABEL)
                    self.method_other_var.set(method_value)

                widget = ttk.Combobox(
                    method_frame,
                    values=[*METHOD_OPTIONS, CUSTOM_METHOD_LABEL],
                    state="readonly",
                    width=18,
                    textvariable=self.method_choice_var,
                )
                widget.pack(side="left", padx=(0, 6))
                self.method_other_entry = ttk.Entry(
                    method_frame,
                    width=12,
                    textvariable=self.method_other_var,
                )
                self.method_other_entry.pack(side="left")
                widget.bind("<<ComboboxSelected>>", self._on_method_choice_changed)
                self._on_method_choice_changed()
            elif col == EXPIRY_COLUMN:
                expiry_var = tk.StringVar(value=values.get(col, ""))
                expiry_frame = ttk.Frame(frm)
                expiry_frame.grid(row=i, column=1, sticky="ew", pady=4)
                widget = ttk.Entry(expiry_frame, width=22, textvariable=expiry_var)
                widget.pack(side="left", padx=(0, 6))
                ttk.Button(
                    expiry_frame,
                    text="Vælg dato",
                    command=lambda var=expiry_var: self._pick_date(var),
                ).pack(side="left")
                self.entry_vars[col] = expiry_var
            else:
                widget = ttk.Entry(frm, width=31)
                widget.insert(0, values.get(col, ""))
                widget.grid(row=i, column=1, sticky="ew", pady=4)

            self.entries[col] = widget

        button_row = len(columns)
        btn_frm = ttk.Frame(frm)
        btn_frm.grid(row=button_row, column=0, columnspan=2, pady=(10, 0), sticky="e")

        ttk.Button(btn_frm, text="Gem", command=self._on_save).pack(side="left", padx=(0, 8))
        ttk.Button(btn_frm, text="Annuller", command=self._on_cancel).pack(side="left")

        self.bind("<Return>", lambda _e: self._on_save())
        self.bind("<Escape>", lambda _e: self._on_cancel())

        self.update_idletasks()
        x = parent.winfo_rootx() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_rooty() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"+{max(x, 40)}+{max(y, 40)}")

    def _on_save(self):
        values = {}
        for col, widget in self.entries.items():
            if col in self.entry_vars:
                values[col] = self.entry_vars[col].get().strip()
            else:
                values[col] = widget.get().strip()

        if not values.get("Post"):
            messagebox.showerror("Fejl", "'Post' må ikke være tom.", parent=self)
            return

        if not values.get("Udbyder"):
            messagebox.showerror("Fejl", "'Udbyder' må ikke være tom.", parent=self)
            return

        amount_str = values.get("Beløb", "").replace(".", "").replace(" ", "")
        amount_str = amount_str.removeprefix("kr").strip()

        if not amount_str.isdigit():
            messagebox.showerror("Fejl", "'Beløb' skal være et helt tal i kroner uden decimaler.", parent=self)
            return

        values["Beløb"] = str(int(amount_str))

        selected_method = self.method_choice_var.get().strip()
        custom_method = self.method_other_var.get().strip()
        if selected_method == CUSTOM_METHOD_LABEL:
            if not custom_method:
                messagebox.showerror("Fejl", "Skriv en metode, når du vælger 'Andet'.", parent=self)
                return
            values["Metode"] = custom_method
        elif selected_method in METHOD_OPTIONS:
            values["Metode"] = selected_method
        else:
            messagebox.showerror("Fejl", "Vælg en gyldig metode.", parent=self)
            return

        expiry_value = values.get(EXPIRY_COLUMN, "")
        if EXPIRY_COLUMN in self.entries and expiry_value and DatePickerDialog._parse_date(expiry_value) is None:
            messagebox.showerror("Fejl", "Udløber skal være en gyldig dato.", parent=self)
            return

        self.result = values
        self.destroy()

    def _on_cancel(self):
        self.result = None
        self.destroy()

    def _pick_date(self, variable):
        dlg = DatePickerDialog(self, initial_value=variable.get().strip())
        self.wait_window(dlg)
        if dlg.result is not None:
            variable.set(dlg.result)

    def _on_method_choice_changed(self, _event=None):
        if self.method_other_entry is None:
            return
        if self.method_choice_var.get() == CUSTOM_METHOD_LABEL:
            self.method_other_entry.state(["!disabled"])
            self.method_other_entry.focus_set()
        else:
            self.method_other_entry.state(["disabled"])
            self.method_other_var.set("")


class BudgetApp(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title(APP_TITLE)
        apply_app_icon(self)
        self.geometry("980x620")
        self.minsize(860, 520)

        self.columns = DEFAULT_COLUMNS.copy()
        self.items = []
        self.dark_mode_var = tk.BooleanVar(value=False)
        self.table_font_size_var = tk.IntVar(value=9)
        self.heading_font_size_var = tk.IntVar(value=10)
        self.column_text_styles = {}
        self.style = ttk.Style(self)
        self.indstillinger_menu = None
        self.scrollbar = None
        self.post_tree = None
        self.table_frame = None
        self._syncing_selection = False
        self._syncing_scroll = False
        self.sort_column = "Post"
        self.sort_reverse = False
        self.default_ui_font_family = get_windows_ui_font(self)
        self.app_font_family = self.default_ui_font_family

        self._create_menu()
        self._build_ui()
        self._load_local_data()
        self._apply_theme()
        self.bind_all("<Button-1>", self._on_global_click, add="+")

    def _create_menu(self):
        menu = tk.Menu(self)

        self.indstillinger_menu = tk.Menu(menu, tearoff=0)
        self.indstillinger_menu.add_command(label="Importer budget...", command=self.import_budget)
        self.indstillinger_menu.add_command(label="Eksporter budget...", command=self.export_budget)
        self.indstillinger_menu.add_separator()
        self.indstillinger_menu.add_command(label="Tilføj 'Udløber'-kolonne", command=self.add_expiry_column)
        self.indstillinger_menu.add_command(label="Tilføj kolonne...", command=self.add_custom_column)
        self.indstillinger_menu.add_checkbutton(
            label="Dark mode",
            variable=self.dark_mode_var,
            command=self.toggle_dark_mode,
        )
        self.indstillinger_menu.add_command(label="Tekststørrelse i skema...", command=self.change_table_font_size)
        self.indstillinger_menu.add_command(
            label="Skriftstørrelse på kolonneoverskrifter...",
            command=self.change_heading_font_size,
        )
        self.indstillinger_menu.add_command(label="App-font...", command=self.change_app_font)
        self.indstillinger_menu.add_command(label="Tekststil for kolonner...", command=self.change_column_text_styles)
        self.indstillinger_menu.add_separator()
        self.indstillinger_menu.add_command(label="Nulstil data", command=self.reset_data)

        menu.add_cascade(label="Indstillinger", menu=self.indstillinger_menu)
        self.config(menu=menu)

    def _build_ui(self):
        self.root_frame = ttk.Frame(self, padding=12)
        self.root_frame.pack(fill="both", expand=True)

        btns = ttk.Frame(self.root_frame)
        btns.pack(fill="x", pady=(0, 10))

        ttk.Button(btns, text="Tilføj post", command=self.add_item).pack(side="left", padx=(0, 8))
        ttk.Button(btns, text="Rediger post", command=self.edit_item).pack(side="left", padx=(0, 8))
        ttk.Button(btns, text="Slet post", command=self.delete_item).pack(side="left")

        self.reminder_frame = ttk.Frame(btns)
        self.reminder_frame.pack(side="right", anchor="ne")

        self.table_frame = ttk.Frame(self.root_frame)
        self.table_frame.pack(fill="both", expand=True)

        self.post_tree = ttk.Treeview(self.table_frame, columns=("Post",), show="headings", selectmode="browse")
        self.post_tree.pack(side="left", fill="y")

        visible_columns = [col for col in self.columns if col != "Post"]
        self.tree = ttk.Treeview(self.table_frame, columns=visible_columns, show="headings", selectmode="browse")
        self.tree.pack(side="left", fill="both", expand=True)

        self.scrollbar = ttk.Scrollbar(self.table_frame, orient="vertical", command=self._on_scrollbar_scroll)
        self.tree.configure(yscrollcommand=self._on_main_tree_scroll)
        self.post_tree.configure(yscrollcommand=self._on_post_tree_scroll)
        self.tree.bind("<<TreeviewSelect>>", lambda _e: self._sync_tree_selection(self.tree))
        self.post_tree.bind("<<TreeviewSelect>>", lambda _e: self._sync_tree_selection(self.post_tree))

        self._configure_tree_headings()

        self._apply_column_sizes()

        total_wrap = ttk.Frame(self.root_frame)
        total_wrap.pack(fill="x", pady=(12, 0))

        self.credit_label = tk.Label(
            self,
            text="Udviklet af Lars Gade",
            font=(self.app_font_family, 8),
            fg="#7a7a7a",
            borderwidth=0,
            padx=0,
            pady=0,
        )
        self.credit_label.place(relx=0.0, rely=1.0, x=6, y=-4, anchor="sw")
        self.total_label = ttk.Label(total_wrap, text="0 kr.", font=(self.app_font_family, 16, "bold"))
        self.total_label.pack(side="right")

    def _apply_column_sizes(self):
        if self.post_tree is not None and "Post" in self.columns:
            self.post_tree.column("Post", width=220, anchor="w")

        for col in self.columns:
            if col == "Post":
                continue
            if col == "Beløb":
                self.tree.column(col, width=130, anchor="e")
            elif col == EXPIRY_COLUMN:
                self.tree.column(col, width=170, anchor="e")
            elif col in ("Post", "Udbyder"):
                self.tree.column(col, width=220, anchor="w")
            else:
                self.tree.column(col, width=170, anchor="w")

    def _apply_theme(self):
        self.style.theme_use("clam")

        if self.dark_mode_var.get():
            bg = "#1f1f1f"
            fg = "#f2f2f2"
            odd = "#272727"
            even = "#353535"
            heading_bg = "#3b3b3b"
            menu_bg = "#2a2a2a"
            menu_fg = "#f2f2f2"
        else:
            bg = "#f4f4f4"
            fg = "#101010"
            odd = "#ffffff"
            even = "#ececec"
            heading_bg = "#dcdcdc"
            menu_bg = "#f4f4f4"
            menu_fg = "#101010"

        self.configure(bg=bg)
        if hasattr(self, "credit_label"):
            credit_fg = "#a8a8a8" if self.dark_mode_var.get() else "#7a7a7a"
            self.credit_label.configure(bg=bg, fg=credit_fg, font=(self.app_font_family, 8))
        if hasattr(self, "total_label"):
            self.total_label.configure(font=(self.app_font_family, 16, "bold"))
        self.style.configure("TFrame", background=bg)
        self.style.configure("TLabel", background=bg, foreground=fg, font=(self.app_font_family, 10))
        self.style.configure("TButton", padding=6, font=(self.app_font_family, 10))
        self.style.configure("TEntry", font=(self.app_font_family, 10))
        self.style.configure("TCombobox", font=(self.app_font_family, 10))
        self.style.configure("TSpinbox", font=(self.app_font_family, 10))

        self.style.configure(
            "Main.Treeview",
            background=odd,
            foreground=fg,
            fieldbackground=odd,
            rowheight=max(24, self.table_font_size_var.get() + 14),
            bordercolor=heading_bg,
            font=(
                self.app_font_family,
                self.table_font_size_var.get(),
                "normal",
            ),
        )
        self.style.configure(
            "Post.Treeview",
            background=odd,
            foreground=fg,
            fieldbackground=odd,
            rowheight=max(24, self.table_font_size_var.get() + 14),
            bordercolor=heading_bg,
            font=(
                self.app_font_family,
                self.table_font_size_var.get(),
                "normal",
            ),
        )
        self.style.map("Main.Treeview", background=[("selected", "#4f7fb8")], foreground=[("selected", "#ffffff")])
        self.style.map("Post.Treeview", background=[("selected", "#4f7fb8")], foreground=[("selected", "#ffffff")])
        self.style.configure(
            "Treeview.Heading",
            background=heading_bg,
            foreground=fg,
            font=(self.app_font_family, self.heading_font_size_var.get(), "bold"),
        )
        heading_hover_color = "#000000" if self.dark_mode_var.get() else fg
        self.style.map(
            "Treeview.Heading",
            foreground=[("active", heading_hover_color), ("pressed", heading_hover_color)],
        )

        self.tree.configure(style="Main.Treeview")
        if self.post_tree is not None:
            self.post_tree.configure(style="Post.Treeview")

        self.tree.tag_configure(
            "main_oddrow",
            background=odd,
            foreground=fg,
            font=(
                self.app_font_family,
                self.table_font_size_var.get(),
                "normal",
            ),
        )
        self.tree.tag_configure(
            "main_evenrow",
            background=even,
            foreground=fg,
            font=(
                self.app_font_family,
                self.table_font_size_var.get(),
                "normal",
            ),
        )
        if self.post_tree is not None:
            self.post_tree.tag_configure(
                "post_oddrow",
                background=odd,
                foreground=fg,
                font=(
                    self.app_font_family,
                    self.table_font_size_var.get(),
                    "normal",
                ),
            )
            self.post_tree.tag_configure(
                "post_evenrow",
                background=even,
                foreground=fg,
                font=(
                    self.app_font_family,
                    self.table_font_size_var.get(),
                    "normal",
                ),
            )

        if self.indstillinger_menu is not None:
            self.indstillinger_menu.configure(background=menu_bg, foreground=menu_fg)

    def toggle_dark_mode(self):
        self._apply_theme()
        self._refresh_table()

    def change_table_font_size(self):
        selected_size = simpledialog.askinteger(
            "Tekststørrelse",
            "Vælg tekststørrelse for budgetskema (8-22):",
            parent=self,
            minvalue=8,
            maxvalue=22,
            initialvalue=self.table_font_size_var.get(),
        )
        if selected_size is None:
            return

        self.table_font_size_var.set(selected_size)
        self._apply_theme()
        self._refresh_table()

    def change_heading_font_size(self):
        selected_size = simpledialog.askinteger(
            "Kolonneoverskrifter",
            "Vælg tekststørrelse for kolonneoverskrifter (8-24):",
            parent=self,
            minvalue=8,
            maxvalue=24,
            initialvalue=self.heading_font_size_var.get(),
        )
        if selected_size is None:
            return

        self.heading_font_size_var.set(selected_size)
        self._apply_theme()
        self._refresh_table()

    def change_app_font(self):
        available_fonts = sorted(set(tkfont.families(self)))
        selected_font = simpledialog.askstring(
            "App-font",
            "Skriv font-navn til appen (fx Segoe UI, Arial, Calibri):",
            parent=self,
            initialvalue=self.app_font_family,
        )
        if selected_font is None:
            return

        selected_font = selected_font.strip()
        if not selected_font:
            return

        if selected_font not in available_fonts:
            messagebox.showerror("Fejl", f"Fonten '{selected_font}' findes ikke på systemet.")
            return

        self.app_font_family = selected_font
        self._apply_theme()
        self._refresh_table()

    def change_column_text_styles(self):
        if not self.columns:
            return

        available_columns = ", ".join(self.columns)
        chosen_column = simpledialog.askstring(
            "Tekststil for kolonne",
            f"Vælg kolonne ({available_columns}):",
            parent=self,
        )
        if chosen_column is None:
            return

        chosen_column = chosen_column.strip()
        if chosen_column not in self.columns:
            messagebox.showerror("Fejl", "Ugyldigt kolonnenavn.")
            return

        current_style = self.column_text_styles.get(chosen_column, "normal")
        chosen_style = simpledialog.askstring(
            "Tekststil",
            "Vælg stil: normal, fed, kursiv, understreget",
            parent=self,
            initialvalue=current_style,
        )
        if chosen_style is None:
            return

        style_key = chosen_style.strip().lower()
        valid_styles = {"normal", "fed", "kursiv", "understreget"}
        if style_key not in valid_styles:
            messagebox.showerror("Fejl", "Ugyldig stil. Brug: normal, fed, kursiv eller understreget.")
            return

        if style_key == "normal":
            self.column_text_styles.pop(chosen_column, None)
        else:
            self.column_text_styles[chosen_column] = style_key
        self._refresh_table()

    @staticmethod
    def _render_column_style(value, style):
        text = str(value)
        if style == "fed":
            return f"**{text}**"
        if style == "kursiv":
            return f"/{text}/"
        if style == "understreget":
            return "".join(f"{ch}\u0332" for ch in text)
        return text

    def _on_scrollbar_scroll(self, *args):
        self.tree.yview(*args)
        if self.post_tree is not None:
            self.post_tree.yview(*args)

    def _on_main_tree_scroll(self, first, last):
        if self._syncing_scroll:
            return
        self._syncing_scroll = True
        try:
            if self.post_tree is not None:
                self.post_tree.yview_moveto(first)
            self._on_shared_scroll(first, last)
        finally:
            self._syncing_scroll = False

    def _on_post_tree_scroll(self, first, last):
        if self._syncing_scroll:
            return
        self._syncing_scroll = True
        try:
            self.tree.yview_moveto(first)
            self._on_shared_scroll(first, last)
        finally:
            self._syncing_scroll = False

    def _on_shared_scroll(self, first, last):
        if self.scrollbar:
            self.scrollbar.set(first, last)
        if float(first) <= 0.0 and float(last) >= 1.0:
            if self.scrollbar and self.scrollbar.winfo_manager():
                self.scrollbar.pack_forget()
        else:
            if self.scrollbar and not self.scrollbar.winfo_manager():
                self.scrollbar.pack(side="right", fill="y")

    def _sync_tree_selection(self, source_tree):
        if self._syncing_selection:
            return
        self._syncing_selection = True
        try:
            selected = source_tree.selection()
            other_tree = self.post_tree if source_tree is self.tree else self.tree
            if other_tree is not None:
                other_tree.selection_set(selected)
        finally:
            self._syncing_selection = False

    def _on_global_click(self, event):
        widget = event.widget
        if widget in {self.tree, self.post_tree}:
            row = widget.identify_row(event.y)
            if not row:
                self.tree.selection_remove(self.tree.selection())
                if self.post_tree is not None:
                    self.post_tree.selection_remove(self.post_tree.selection())
            return

        keep_selection_classes = {
            "TButton",
            "Button",
            "TEntry",
            "Entry",
            "TCombobox",
            "Combobox",
            "TSpinbox",
            "Spinbox",
            "TScrollbar",
            "Scrollbar",
            "Menu",
        }
        if widget.winfo_class() in keep_selection_classes:
            return

        parent = widget
        while parent is not None:
            if parent in {self.tree, self.post_tree}:
                return
            parent = getattr(parent, "master", None)

        self.tree.selection_remove(self.tree.selection())
        if self.post_tree is not None:
            self.post_tree.selection_remove(self.post_tree.selection())

    def _expiry_upcoming(self):
        if EXPIRY_COLUMN not in self.columns:
            return []

        today = date.today()
        upcoming = []
        for item in self.items:
            parsed = DatePickerDialog._parse_date(item.get(EXPIRY_COLUMN, ""))
            if parsed is None:
                continue
            days_left = (parsed - today).days
            if 0 <= days_left <= 5:
                upcoming.append((days_left, item.get("Post", "Post"), parsed))

        upcoming.sort(key=lambda t: (t[0], t[1].lower()))
        return upcoming

    def _refresh_table(self):
        self.tree.delete(*self.tree.get_children())
        if self.post_tree is not None:
            self.post_tree.delete(*self.post_tree.get_children())
        self._sort_items()

        total = 0
        for i, item in enumerate(self.items):
            amount = int(item.get("Beløb", "0") or 0)
            total += amount

            row_values = []
            post_value = item.get("Post", "")
            post_style = self.column_text_styles.get("Post", "normal")
            post_value = self._render_column_style(post_value, post_style)
            for col in self.columns:
                if col == "Post":
                    continue
                value = item.get(col, "")
                if col == "Beløb":
                    value = self._format_dkk(value)
                value = self._render_column_style(value, self.column_text_styles.get(col, "normal"))
                row_values.append(value)

            main_tag = "main_evenrow" if i % 2 else "main_oddrow"
            post_tag = "post_evenrow" if i % 2 else "post_oddrow"
            self.tree.insert("", "end", iid=str(i), values=row_values, tags=(main_tag,))
            if self.post_tree is not None:
                self.post_tree.insert("", "end", iid=str(i), values=(post_value,), tags=(post_tag,))

        self.total_label.config(text=self._format_dkk(str(total)))

        for child in self.reminder_frame.winfo_children():
            child.destroy()

        for days_left, post_name, exp_date in self._expiry_upcoming():
            day_text = "i dag" if days_left == 0 else f"om {days_left} dage"
            reminder_text = f"Reminder: '{post_name}' udløber {day_text} ({exp_date.strftime('%d-%m-%Y')})"
            label = tk.Label(
                self.reminder_frame,
                text=reminder_text,
                bg="#92e18a",
                fg="#003b00",
                padx=10,
                pady=5,
                font=(self.app_font_family, 9, "bold"),
                anchor="e",
            )
            label.pack(side="top", anchor="e", pady=(0, 4))

        self._save_local_data()

    def _rebuild_columns(self):
        visible_columns = [col for col in self.columns if col != "Post"]
        self.tree["columns"] = visible_columns
        if self.post_tree is not None:
            self.post_tree["columns"] = ("Post",) if "Post" in self.columns else ()
        if self.sort_column not in self.columns:
            self.sort_column = "Post" if "Post" in self.columns else (self.columns[0] if self.columns else "")
            self.sort_reverse = False
        self._configure_tree_headings()
        self._apply_column_sizes()
        self._refresh_table()

    def _configure_tree_headings(self):
        if self.post_tree is not None and "Post" in self.columns:
            post_arrow = ""
            if "Post" == self.sort_column:
                post_arrow = " ↓" if self.sort_reverse else " ↑"
            self.post_tree.heading(
                "Post",
                text=f"Post{post_arrow}",
                command=lambda: self._on_heading_click("Post"),
            )

        for col in self.columns:
            if col == "Post":
                continue
            arrow = ""
            if col == self.sort_column:
                arrow = " ↓" if self.sort_reverse else " ↑"
            self.tree.heading(
                col,
                text=f"{col}{arrow}",
                command=lambda c=col: self._on_heading_click(c),
            )

    def _on_heading_click(self, col):
        if col == self.sort_column:
            self.sort_reverse = not self.sort_reverse
        else:
            self.sort_column = col
            self.sort_reverse = False
        self._configure_tree_headings()
        self._refresh_table()

    def _sort_items(self):
        sort_col = self.sort_column if self.sort_column in self.columns else "Post"

        def sort_key(row):
            value = row.get(sort_col, "")
            if sort_col == "Beløb":
                try:
                    return int(str(value).replace(".", "").replace(" ", ""))
                except ValueError:
                    return 0
            if sort_col == EXPIRY_COLUMN:
                parsed = DatePickerDialog._parse_date(str(value).strip())
                return parsed or date.max
            return str(value).lower()

        self.items.sort(key=sort_key, reverse=self.sort_reverse)

    @staticmethod
    def _format_dkk(amount_str):
        try:
            amount = int(str(amount_str).replace(".", "").replace(" ", ""))
        except ValueError:
            amount = 0
        return f"{amount:,}".replace(",", ".") + " kr."

    def add_item(self):
        dlg = BudgetItemDialog(self, self.columns)
        self.wait_window(dlg)
        if dlg.result:
            self.items.append(dlg.result)
            self._refresh_table()

    def _selected_index(self):
        selected = self.tree.selection()
        if not selected and self.post_tree is not None:
            selected = self.post_tree.selection()
        if not selected:
            return None
        try:
            idx = int(selected[0])
        except (TypeError, ValueError):
            return None
        if idx < 0 or idx >= len(self.items):
            return None
        return idx

    def edit_item(self):
        idx = self._selected_index()
        if idx is None:
            messagebox.showinfo("Info", "Vælg en post først.")
            return

        dlg = BudgetItemDialog(self, self.columns, initial_values=self.items[idx])
        self.wait_window(dlg)
        if dlg.result:
            self.items[idx] = dlg.result
            self._refresh_table()

    def delete_item(self):
        idx = self._selected_index()
        if idx is None:
            messagebox.showinfo("Info", "Vælg en post først.")
            return

        name = self.items[idx].get("Post", "post")
        if messagebox.askyesno("Slet", f"Vil du slette '{name}'?"):
            del self.items[idx]
            self._refresh_table()

    def add_custom_column(self):
        col_name = simpledialog.askstring("Ny kolonne", "Navn på ny kolonne:", parent=self)
        if not col_name:
            return

        col_name = col_name.strip()
        if not col_name:
            return

        if col_name in self.columns:
            messagebox.showerror("Fejl", "Kolonnen findes allerede.")
            return

        self.columns.append(col_name)
        for item in self.items:
            item.setdefault(col_name, "")

        self._rebuild_columns()

    def add_expiry_column(self):
        if EXPIRY_COLUMN in self.columns:
            messagebox.showinfo("Info", "Kolonnen 'Udløber' findes allerede.")
            return

        self.columns.append(EXPIRY_COLUMN)
        for item in self.items:
            item.setdefault(EXPIRY_COLUMN, "")

        self._rebuild_columns()

    def export_budget(self):
        path = filedialog.asksaveasfilename(
            title="Eksporter budget",
            defaultextension=".json",
            filetypes=[("JSON", "*.json"), ("CSV", "*.csv")],
        )
        if not path:
            return

        try:
            if path.lower().endswith(".csv"):
                with open(path, "w", encoding="utf-8", newline="") as file:
                    writer = csv.DictWriter(file, fieldnames=self.columns)
                    writer.writeheader()
                    for item in self.items:
                        writer.writerow({c: item.get(c, "") for c in self.columns})
            else:
                payload = {
                    "columns": self.columns,
                    "items": self.items,
                    "settings": {
                        "dark_mode": self.dark_mode_var.get(),
                        "table_font_size": self.table_font_size_var.get(),
                        "heading_font_size": self.heading_font_size_var.get(),
                        "app_font_family": self.app_font_family,
                        "column_text_styles": self.column_text_styles,
                    },
                }
                with open(path, "w", encoding="utf-8") as file:
                    json.dump(payload, file, ensure_ascii=False, indent=2)
            messagebox.showinfo("Eksport", "Budget blev eksporteret.")
        except Exception as exc:
            messagebox.showerror("Fejl", f"Kunne ikke eksportere: {exc}")

    def import_budget(self):
        path = filedialog.askopenfilename(
            title="Importer budget",
            filetypes=[("Budget-filer", "*.json *.csv"), ("Alle filer", "*.*")],
        )
        if not path:
            return

        try:
            imported_dark_mode = self.dark_mode_var.get()
            imported_font_size = self.table_font_size_var.get()
            imported_heading_size = self.heading_font_size_var.get()
            imported_app_font = self.app_font_family
            imported_column_text_styles = dict(self.column_text_styles)
            if path.lower().endswith(".csv"):
                with open(path, "r", encoding="utf-8", newline="") as file:
                    reader = csv.DictReader(file)
                    cols = reader.fieldnames or DEFAULT_COLUMNS.copy()
                    rows = [dict(row) for row in reader]
            else:
                with open(path, "r", encoding="utf-8") as file:
                    payload = json.load(file)
                    cols = payload.get("columns", DEFAULT_COLUMNS.copy())
                    rows = payload.get("items", [])
                    imported_dark_mode = payload.get("settings", {}).get("dark_mode", imported_dark_mode)
                    imported_font_size = payload.get("settings", {}).get("table_font_size", imported_font_size)
                    imported_heading_size = payload.get("settings", {}).get("heading_font_size", imported_heading_size)
                    imported_app_font = payload.get("settings", {}).get("app_font_family", imported_app_font)
                    imported_column_text_styles = payload.get("settings", {}).get(
                        "column_text_styles",
                        imported_column_text_styles,
                    )

            for required in DEFAULT_COLUMNS:
                if required not in cols:
                    raise ValueError(f"Mangler obligatorisk kolonne: {required}")

            self.columns = cols
            self.items = []
            for row in rows:
                fixed = {col: str(row.get(col, "")).strip() for col in self.columns}
                amount = fixed.get("Beløb", "0").replace(".", "").replace(" ", "")
                fixed["Beløb"] = str(int(amount or "0"))
                if not fixed.get("Metode"):
                    fixed["Metode"] = METHOD_OPTIONS[0]
                if EXPIRY_COLUMN in fixed and fixed[EXPIRY_COLUMN] and DatePickerDialog._parse_date(fixed[EXPIRY_COLUMN]) is None:
                    fixed[EXPIRY_COLUMN] = ""
                self.items.append(fixed)

            self.dark_mode_var.set(bool(imported_dark_mode))
            self.table_font_size_var.set(max(8, min(22, int(imported_font_size))))
            self.heading_font_size_var.set(max(8, min(24, int(imported_heading_size))))
            if imported_app_font in set(tkfont.families(self)):
                self.app_font_family = imported_app_font
            else:
                self.app_font_family = self.default_ui_font_family
            cleaned_styles = {}
            valid_styles = {"fed", "kursiv", "understreget"}
            if isinstance(imported_column_text_styles, dict):
                for col, style in imported_column_text_styles.items():
                    if col in self.columns and style in valid_styles:
                        cleaned_styles[col] = style
            self.column_text_styles = cleaned_styles
            self._apply_theme()
            self._rebuild_columns()
            messagebox.showinfo("Import", "Budget blev importeret.")

        except Exception as exc:
            messagebox.showerror("Fejl", f"Kunne ikke importere: {exc}")

    def reset_data(self):
        if not messagebox.askyesno("Nulstil", "Slet alle poster og kolonner?"):
            return

        self.columns = DEFAULT_COLUMNS.copy()
        self.items = []
        self._rebuild_columns()

    def _save_local_data(self):
        try:
            payload = {
                "columns": self.columns,
                "items": self.items,
                "settings": {
                    "dark_mode": self.dark_mode_var.get(),
                    "table_font_size": self.table_font_size_var.get(),
                    "heading_font_size": self.heading_font_size_var.get(),
                    "app_font_family": self.app_font_family,
                    "column_text_styles": self.column_text_styles,
                },
            }
            DATA_FILE.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
        except Exception:
            pass

    def _load_local_data(self):
        if not DATA_FILE.exists():
            self._refresh_table()
            return

        try:
            payload = json.loads(DATA_FILE.read_text(encoding="utf-8"))
            cols = payload.get("columns", DEFAULT_COLUMNS.copy())
            rows = payload.get("items", [])
            dark_mode = payload.get("settings", {}).get("dark_mode", False)
            table_font_size = payload.get("settings", {}).get("table_font_size", 9)
            heading_font_size = payload.get("settings", {}).get("heading_font_size", 10)
            app_font_family = payload.get("settings", {}).get("app_font_family", self.default_ui_font_family)
            imported_column_text_styles = payload.get("settings", {}).get("column_text_styles", {})

            for required in DEFAULT_COLUMNS:
                if required not in cols:
                    cols = DEFAULT_COLUMNS.copy()
                    rows = []
                    break

            self.columns = cols
            self.items = rows
            self.dark_mode_var.set(bool(dark_mode))
            self.table_font_size_var.set(max(8, min(22, int(table_font_size))))
            self.heading_font_size_var.set(max(8, min(24, int(heading_font_size))))
            if app_font_family in set(tkfont.families(self)):
                self.app_font_family = app_font_family
            else:
                self.app_font_family = self.default_ui_font_family
            cleaned_styles = {}
            valid_styles = {"fed", "kursiv", "understreget"}
            if isinstance(imported_column_text_styles, dict):
                for col, style in imported_column_text_styles.items():
                    if col in self.columns and style in valid_styles:
                        cleaned_styles[col] = style
            self.column_text_styles = cleaned_styles
            self._apply_theme()
            self._rebuild_columns()
        except Exception:
            self.columns = DEFAULT_COLUMNS.copy()
            self.items = []
            self.dark_mode_var.set(False)
            self.table_font_size_var.set(9)
            self.heading_font_size_var.set(10)
            self.app_font_family = self.default_ui_font_family
            self.column_text_styles = {}
            self._apply_theme()
            self._rebuild_columns()


if __name__ == "__main__":
    app = BudgetApp()
    app.mainloop()
