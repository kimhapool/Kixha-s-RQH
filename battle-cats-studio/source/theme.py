"""Visual system for the Windows character editor."""

STYLE = """
QWidget { font-family: 'Malgun Gothic'; font-size: 13px; color: #1E3437; background: #F3F5F2; }
#sidebar { background: #102C30; }
#sidebar QLabel { background: transparent; color: #EEF6EC; }
#brand { font-family: 'Segoe UI'; font-size: 19px; font-weight: 900; letter-spacing: 1.4px; line-height: 1; color: #ECF8D2; }
#sideSecondary, #sourceLabel { color: #A4BBB7; font-size: 12px; }
#sourceLabel { color: #D7E6DC; }
#sideSection { color: #C6E77B; font-size: 12px; font-weight: 800; }
#shopToggle { color: #EEF6EC; background: transparent; font-weight: 700; spacing: 8px; }
#powered { color: #86A19D; font-size: 10px; padding-top: 10px; }
#heading { color: #173838; font-size: 29px; font-weight: 900; }
#secondary { color: #718985; font-size: 12px; }
#badge { background: #E1EECF; color: #315B37; border-radius: 12px; padding: 9px 14px; font-weight: 800; font-size: 11px; }
#panel { background: #FFFDF9; border: 1px solid #DCE5DC; border-radius: 16px; }
#panel QLabel, #panel QScrollArea { background: transparent; }
#panelTitle { font-size: 15px; font-weight: 800; color: #29494B; }
#selectionTitle { font-size: 24px; font-weight: 900; color: #173838; }
#subheading { font-size: 14px; font-weight: 800; }
#fieldLabel { color: #57716D; font-size: 12px; font-weight: 700; }
QLineEdit, QComboBox, QSpinBox { background: #F7F9F5; border: 1px solid #D1DED4; border-radius: 9px; padding: 10px 11px; min-height: 22px; color: #1E3437; }
QLineEdit:focus, QComboBox:focus, QSpinBox:focus { border: 2px solid #629E65; }
QLineEdit:disabled, QComboBox:disabled, QSpinBox:disabled { background: #E9EEEA; color: #91A49C; }
QListWidget { border: none; outline: none; background: transparent; }
#cats::item { padding: 11px 10px; border-radius: 9px; margin-bottom: 3px; }
#cats::item:selected { background: #E0EFCB; color: #265A3E; }
#cats::item:hover:!selected { background: #EFF5E9; }
#queue { color: #DDEEE0; background: #102C30; }
#queue::item { padding: 9px 5px; border-bottom: 1px solid #315257; }
QPushButton { border-radius: 9px; padding: 12px 14px; font-weight: 800; }
QPushButton:disabled { color: #94A7A0; background: #E0E7E2; }
#sideButton { color: #F1F8EB; background: #25474A; text-align: left; }
#sideButton:hover { background: #356065; }
#removeButton { color: #BFD3CB; background: transparent; border: 1px solid #47696B; }
#removeButton:hover { background: #25474A; }
#exportButton { color: #20392D; background: #C9EC79; font-size: 14px; padding: 16px; }
#exportButton:hover { background: #D7F598; }
#primaryButton { color: #FFFFFF; background: #27704F; padding: 14px; }
#primaryButton:hover { background: #338B61; }
#outlineButton { color: #2C704E; background: #FFFDF9; border: 1px solid #8BB69D; }
#outlineButton:hover { background: #ECF5E6; }
#editorTabs::pane { border: 0; background: #FFFDF9; }
QTabBar::tab { background: #ECF1EB; color: #58766C; padding: 10px 13px; margin-right: 4px; border-radius: 8px; }
QTabBar::tab:selected { background: #DDEFC7; color: #275C3C; font-weight: 800; }
QTabBar::tab:hover:!selected { background: #E3EBE1; }
#abilityCard { background: #F6F9F3; border: 1px solid #DCE8D7; border-radius: 9px; }
#abilityIcon { background: #DDEFC7; border-radius: 7px; color: #326541; font-family: Arial; font-size: 11px; font-weight: 800; }
#abilityLabel { color: #304F4B; font-size: 12px; }
QCheckBox { background: transparent; spacing: 8px; }
QCheckBox::indicator { width: 18px; height: 18px; }
QProgressBar { background: #DBE9DF; border: none; border-radius: 4px; height: 8px; }
QProgressBar::chunk { background: #83BD62; border-radius: 4px; }
QSplitter::handle { background: transparent; width: 12px; }

/* Graphic studio system: ink, paper, and a single electric accent. */
QWidget { font-family: 'Malgun Gothic'; font-size: 13px; color: #202A2C; background: #F0F0E9; }
#sidebar { background: #151D20; }
#sidebar QLabel { color: #F8F8ED; background: transparent; }
#brand { font-family: 'Bahnschrift'; font-size: 20px; font-weight: 900; letter-spacing: 1.6px; color: #F8F8ED; }
#sideSecondary, #sourceLabel { color: #ABBDB7; font-size: 12px; }
#sideSection { color: #D6F265; font-size: 12px; font-weight: 900; }
#shopToggle { color: #F8F8ED; font-weight: 800; }
#powered { color: #91A39D; font-size: 10px; }
#hero { background: #1C292D; border: 0; }
#hero QLabel { background: transparent; }
#heading { color: #FFFFFF; font-size: 37px; font-weight: 900; }
#secondary { color: #C7D5CC; font-size: 13px; }
#badge { background: #D6F265; color: #1C292D; border-radius: 3px; padding: 6px 11px; font-weight: 900; }
#panel { background: #FFFEFA; border: 1px solid #D0D6D0; border-top: 4px solid #1C292D; border-radius: 5px; }
#panel QLabel, #panel QScrollArea { background: transparent; }
#panelTitle { color: #1D292A; font-size: 16px; font-weight: 900; }
#selectionTitle { color: #172225; font-size: 28px; font-weight: 900; }
#fieldLabel { color: #526460; font-size: 12px; font-weight: 800; }
QLineEdit, QComboBox, QSpinBox { background: #FAFAF5; border: 1px solid #C9D3CB; border-radius: 4px; padding: 10px 11px; min-height: 21px; color: #1D2C2B; }
QLineEdit:focus, QComboBox:focus, QSpinBox:focus { border: 2px solid #222E2E; }
#cats::item { padding: 11px 10px; border-radius: 3px; margin-bottom: 2px; }
#cats::item:selected { background: #D6F265; color: #1A2926; }
#cats::item:hover:!selected { background: #E8EEE2; }
#queue { color: #E9F0E5; background: #151D20; }
#queue::item { border-bottom: 1px solid #354849; }
QPushButton { border-radius: 4px; padding: 12px 14px; font-weight: 900; }
QPushButton:disabled { color: #96A39D; background: #E3E8E1; }
QPushButton:focus { border: 2px solid #6AA787; }
#sideButton { color: #F8FAF0; background: #314444; text-align: left; }
#sideButton:hover { background: #415D59; }
#removeButton { color: #D7E3D6; background: transparent; border: 1px solid #607270; }
#removeButton:hover { background: #314444; }
#exportButton { color: #15211F; background: #D6F265; font-size: 14px; padding: 16px; }
#exportButton:hover { background: #E5FF82; }
#primaryButton { color: #FFFFFF; background: #1C292D; padding: 14px; }
#primaryButton:hover { background: #304447; }
#outlineButton { color: #1C292D; background: #FFFEFA; border: 1px solid #637B72; }
#outlineButton:hover { background: #F0F5E9; }
#editorTabs::pane { border: 0; background: #FFFEFA; }
QTabBar::tab { background: #ECEFE7; color: #4C6159; padding: 10px 13px; margin-right: 3px; border-radius: 3px; }
QTabBar::tab:selected { background: #D6F265; color: #1C292D; font-weight: 900; }
QTabBar::tab:hover:!selected { background: #E2E9DA; }
#abilityCard { background: #F7F8F2; border: 1px solid #D9E1D7; border-radius: 4px; }
QScrollBar:vertical { background: #EFF1E9; width: 9px; margin: 0; }
QScrollBar::handle:vertical { background: #AABAB0; border-radius: 4px; min-height: 35px; }
QScrollBar::add-line:vertical, QScrollBar::sub-line:vertical { height: 0; }
QSplitter::handle { background: transparent; width: 12px; }
"""
