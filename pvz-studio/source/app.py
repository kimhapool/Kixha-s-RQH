"""PvZ Studio desktop interface."""
from __future__ import annotations

from pathlib import Path
import sys
import traceback

from PySide6.QtCore import QObject, QThread, Qt, Signal
from PySide6.QtGui import QColor, QFont, QFontDatabase, QIcon, QPainter, QPainterPath, QPen, QPixmap
from PySide6.QtWidgets import (QApplication, QCheckBox, QComboBox, QDialog, QFileDialog, QFrame,
    QGridLayout, QGroupBox, QHBoxLayout, QInputDialog, QLabel, QLineEdit, QListWidget,
    QListWidgetItem, QMainWindow, QMessageBox, QProgressBar, QPushButton,
    QScrollArea, QSpinBox, QSplitter, QVBoxLayout, QWidget)

from core import (Change, PLANT_COUNT, PLANT_FIELDS, PLANT_KEYS, Project, default_health,
                  ZOMBIE_COUNT, ZOMBIE_FIELDS, ZOMBIE_KEYS)


def icon() -> QIcon:
    image = QPixmap(128, 128)
    image.fill(Qt.GlobalColor.transparent)
    p = QPainter(image)
    p.setRenderHint(QPainter.RenderHint.Antialiasing)
    p.setPen(Qt.PenStyle.NoPen)
    p.setBrush(QColor("#142D29"))
    p.drawRoundedRect(0, 0, 128, 128, 28, 28)
    p.setBrush(QColor("#F3C86A"))
    p.drawEllipse(15, 15, 40, 40)
    path = QPainterPath()
    path.moveTo(76, 107)
    path.cubicTo(38, 88, 37, 49, 94, 25)
    path.cubicTo(116, 57, 114, 89, 76, 107)
    p.setBrush(QColor("#9DDD83"))
    p.drawPath(path)
    p.setPen(QPen(QColor("#355C39"), 4))
    p.drawLine(76, 103, 95, 51)
    p.end()
    return QIcon(image)


class ExportTask(QObject):
    progress = Signal(str)
    done = Signal(str)
    failed = Signal(str)
    finished = Signal()

    def __init__(self, project: Project, path: Path):
        super().__init__()
        self.project, self.path = project, path

    def run(self):
        try:
            self.done.emit(str(self.project.export(self.path, self.progress.emit)))
        except Exception as exc:
            self.failed.emit(f"{exc}\n\n{traceback.format_exc(limit=3)}")
        finally:
            self.finished.emit()


class BulkDialog(QDialog):
    """Choose only the fields that should overwrite all matching slots."""

    def __init__(self, project: Project, parent: QWidget):
        super().__init__(parent)
        self.setWindowTitle("전체 유닛 일괄 적용")
        self.setMinimumSize(860, 520)
        self.controls: dict[str, dict[str, tuple[QCheckBox, QSpinBox]]] = {}
        layout = QVBoxLayout(self)
        layout.setContentsMargins(24, 22, 24, 22)
        layout.setSpacing(15)
        title = QLabel("전체 유닛 일괄 적용")
        title.setObjectName("bulkTitle")
        layout.addWidget(title)
        groups = QHBoxLayout()
        groups.setSpacing(14)
        for kind, heading, specs, count in (
            ("plant", "식물 53종", PLANT_FIELDS, PLANT_COUNT),
            ("zombie", "좀비 33종", ZOMBIE_FIELDS, ZOMBIE_COUNT),
        ):
            box = QGroupBox(heading)
            grid = QGridLayout(box)
            grid.setHorizontalSpacing(10)
            grid.setVerticalSpacing(12)
            self.controls[kind] = {}
            first = project.values(kind, 0)
            for row, (key, (_offset, label, minimum, maximum)) in enumerate(specs.items()):
                check = QCheckBox(label)
                spin = QSpinBox()
                spin.setButtonSymbols(QSpinBox.ButtonSymbols.NoButtons)
                spin.setRange(minimum, maximum)
                spin.setValue(first[key])
                spin.setEnabled(False)
                check.toggled.connect(spin.setEnabled)
                if key == "damage_percent":
                    spin.setSuffix(" %")
                    spin.setToolTip("100%는 원본 피해량입니다. 공격하지 않는 식물에는 적용할 피해가 없습니다.")
                grid.addWidget(check, row, 0)
                grid.addWidget(spin, row, 1)
                self.controls[kind][key] = (check, spin)
            grid.setColumnStretch(0, 1)
            grid.setRowStretch(len(specs), 1)
            groups.addWidget(box, 1)
        layout.addLayout(groups, 1)
        actions = QHBoxLayout()
        actions.addStretch()
        cancel = QPushButton("취소")
        cancel.clicked.connect(self.reject)
        apply = QPushButton("선택 항목 전체 적용")
        apply.setObjectName("bulkApply")
        apply.clicked.connect(self._accept_selected)
        actions.addWidget(cancel)
        actions.addWidget(apply)
        layout.addLayout(actions)
        self.setStyleSheet("""
            QDialog { background: #f3f2e9; color: #21352d; font-family: 'Malgun Gothic'; }
            #bulkTitle { font-size: 23px; font-weight: 900; color: #183629; }
            QGroupBox { background: #fffefa; border: 1px solid #dedfd0; border-radius: 13px;
                        margin-top: 16px; padding: 16px 12px 12px; font-weight: 800; }
            QGroupBox::title { subcontrol-origin: margin; left: 16px; padding: 0 5px; }
            QCheckBox { color: #324b3a; spacing: 9px; }
            QSpinBox { background: #f8f9f3; border: 1px solid #cbd8c9; border-radius: 8px;
                       padding: 7px 9px; min-width: 112px; }
            QSpinBox:disabled { color: #9aa99b; background: #f0f1ea; }
            QPushButton { border-radius: 8px; padding: 11px 16px; background: #e4eadc; }
            #bulkApply { color: white; background: #27734a; font-weight: 800; }
        """)

    def selected_fields(self) -> dict[str, dict[str, int]]:
        return {kind: {key: spin.value() for key, (check, spin) in group.items() if check.isChecked()}
                for kind, group in self.controls.items()}

    def _accept_selected(self):
        if not any(self.selected_fields().values()):
            QMessageBox.warning(self, "항목을 선택하세요", "전체 적용할 항목을 하나 이상 체크하세요.")
            return
        self.accept()


class Window(QMainWindow):
    def __init__(self):
        super().__init__()
        self.project: Project | None = None
        self.kind = "plant"
        self.index = 0
        self.thread: QThread | None = None
        self.task: ExportTask | None = None
        self._bulk_backup: dict[tuple[str, int], Change] | None = None
        self.setWindowTitle("PvZ Studio · 커스텀 편집기")
        self.setWindowIcon(icon())
        self.resize(1360, 850)
        self.setMinimumSize(1050, 680)
        self._build()
        self._style()
        self._ready(False)

    def _build(self):
        root = QWidget()
        self.setCentralWidget(root)
        row = QHBoxLayout(root)
        row.setContentsMargins(0, 0, 0, 0)
        row.setSpacing(0)

        sidebar = QFrame(objectName="sidebar")
        sidebar.setFixedWidth(252)
        side = QVBoxLayout(sidebar)
        side.setContentsMargins(22, 24, 22, 20)
        side.setSpacing(10)
        brandline = QHBoxLayout()
        mark = QLabel()
        mark.setPixmap(icon().pixmap(40, 40))
        brandline.addWidget(mark)
        brand = QLabel("PVZ\nSTUDIO", objectName="brand")
        brandline.addWidget(brand)
        brandline.addStretch()
        side.addLayout(brandline)
        side.addSpacing(14)
        subtitle = QLabel("Plants vs. Zombies FREE\nAndroid 3.19.0 · ARM64", objectName="sideHint")
        side.addWidget(subtitle)
        side.addSpacing(28)
        side.addWidget(QLabel("설치본", objectName="sideHeading"))
        self.source_label = QLabel("APKS 또는 APK를 열어주세요", objectName="sourceName")
        self.source_label.setWordWrap(True)
        side.addWidget(self.source_label)
        self.open_button = QPushButton("APK / APKS 열기", objectName="sideButton")
        self.open_button.clicked.connect(self._choose)
        side.addWidget(self.open_button)
        side.addSpacing(26)
        side.addWidget(QLabel("게임 설정", objectName="sideHeading"))
        self.unlock = QCheckBox("식물 처음부터 사용")
        self.unlock.setChecked(True)
        self.unlock.toggled.connect(self._unlock)
        side.addWidget(self.unlock)
        side.addSpacing(18)
        side.addWidget(QLabel("변경 대기열", objectName="sideHeading"))
        self.queue = QListWidget(objectName="queue")
        side.addWidget(self.queue, 1)
        remove = QPushButton("선택 변경 제거", objectName="removeButton")
        remove.clicked.connect(self._remove)
        side.addWidget(remove)
        side.addSpacing(10)
        self.export_button = QPushButton("단일 APK 만들기", objectName="exportButton")
        self.export_button.clicked.connect(self._export)
        side.addWidget(self.export_button)
        side.addWidget(QLabel("Powered By Kixha", objectName="powered"), alignment=Qt.AlignmentFlag.AlignCenter)
        row.addWidget(sidebar)

        body = QWidget(objectName="body")
        content = QVBoxLayout(body)
        content.setContentsMargins(30, 24, 30, 22)
        content.setSpacing(18)
        header = QHBoxLayout()
        titlecol = QVBoxLayout()
        titlecol.setSpacing(3)
        titlecol.addWidget(QLabel("게임 데이터 편집", objectName="heading"))
        self.subtitle = QLabel("식물과 좀비의 정의 테이블을 편집합니다", objectName="subheading")
        titlecol.addWidget(self.subtitle)
        header.addLayout(titlecol)
        header.addStretch()
        version = QLabel("PVZ FREE  /  3.19.0", objectName="version")
        header.addWidget(version)
        content.addLayout(header)

        splitter = QSplitter(Qt.Orientation.Horizontal)
        splitter.setChildrenCollapsible(False)
        library = QFrame(objectName="library")
        lib = QVBoxLayout(library)
        lib.setContentsMargins(18, 20, 18, 18)
        lib.setSpacing(12)
        lib.addWidget(QLabel("도감", objectName="panelHeading"))
        tabs = QHBoxLayout()
        tabs.setSpacing(6)
        self.plants_button = QPushButton("식물 53", objectName="segmentActive")
        self.zombies_button = QPushButton("좀비 33", objectName="segment")
        self.plants_button.clicked.connect(lambda: self._kind("plant"))
        self.zombies_button.clicked.connect(lambda: self._kind("zombie"))
        tabs.addWidget(self.plants_button)
        tabs.addWidget(self.zombies_button)
        lib.addLayout(tabs)
        self.search = QLineEdit()
        self.search.setPlaceholderText("이름 또는 번호 검색")
        self.search.textChanged.connect(self._populate)
        lib.addWidget(self.search)
        self.list = QListWidget(objectName="catalog")
        self.list.currentItemChanged.connect(self._selected)
        lib.addWidget(self.list, 1)
        splitter.addWidget(library)

        inspector = QFrame(objectName="inspector")
        edit = QVBoxLayout(inspector)
        edit.setContentsMargins(26, 23, 26, 24)
        edit.setSpacing(14)
        top = QHBoxLayout()
        top.addWidget(QLabel("속성 편집", objectName="panelHeading"))
        top.addStretch()
        self.id_badge = QLabel("#000", objectName="idBadge")
        top.addWidget(self.id_badge)
        edit.addLayout(top)
        self.entity_name = QLabel("개체를 선택하세요", objectName="entityName")
        edit.addWidget(self.entity_name)
        self.entity_kind = QLabel("", objectName="entityKind")
        edit.addWidget(self.entity_kind)
        edit.addSpacing(6)
        edit.addWidget(QLabel("표시 이름", objectName="fieldLabel"))
        self.name = QLineEdit()
        self.name.setMaxLength(40)
        self.name.setPlaceholderText("비워두면 원본 이름 유지")
        edit.addWidget(self.name)
        edit.addSpacing(8)
        self.scroll = QScrollArea()
        self.scroll.setWidgetResizable(True)
        self.scroll.setFrameShape(QFrame.Shape.NoFrame)
        self.scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        self.fields_page = QWidget(objectName="fieldsPage")
        self.grid = QGridLayout(self.fields_page)
        self.grid.setContentsMargins(0, 3, 7, 0)
        self.grid.setHorizontalSpacing(16)
        self.grid.setVerticalSpacing(16)
        self.scroll.setWidget(self.fields_page)
        edit.addWidget(self.scroll, 1)
        self.inputs: dict[str, QSpinBox] = {}
        self.save_button = QPushButton("이 개체 변경 저장", objectName="primaryButton")
        self.save_button.clicked.connect(self._save)
        edit.addWidget(self.save_button)
        self.copy_button = QPushButton("다른 슬롯으로 복제", objectName="outlineButton")
        self.copy_button.setToolTip("선택한 개체의 정의 데이터와 외형을 기존 슬롯에 복사합니다. 게임 동작 분기는 대상 슬롯의 원래 ID를 사용합니다.")
        self.copy_button.clicked.connect(self._copy)
        edit.addWidget(self.copy_button)
        bulk_row = QHBoxLayout()
        self.bulk_button = QPushButton("전체 유닛 일괄 적용", objectName="outlineButton")
        self.bulk_button.clicked.connect(self._bulk)
        self.undo_bulk_button = QPushButton("일괄 적용 되돌리기", objectName="outlineButton")
        self.undo_bulk_button.clicked.connect(self._undo_bulk)
        bulk_row.addWidget(self.bulk_button, 2)
        bulk_row.addWidget(self.undo_bulk_button, 1)
        edit.addLayout(bulk_row)
        splitter.addWidget(inspector)
        splitter.setSizes([365, 700])
        content.addWidget(splitter, 1)
        bottom = QHBoxLayout()
        self.status = QLabel("설치본을 열어주세요", objectName="status")
        bottom.addWidget(self.status)
        bottom.addStretch()
        self.progress = QProgressBar()
        self.progress.setRange(0, 0)
        self.progress.setFixedWidth(130)
        self.progress.hide()
        bottom.addWidget(self.progress)
        content.addLayout(bottom)
        row.addWidget(body, 1)

    def _style(self):
        self.setStyleSheet("""
        QWidget { font-family: 'Malgun Gothic'; font-size: 13px; color: #21352d; background: #f3f2e9; }
        #sidebar { background: #132b27; }
        #sidebar QLabel { color: #f0f2dc; background: transparent; }
        #brand { font-family: 'Segoe UI'; font-size: 19px; font-weight: 900; letter-spacing: 2px; line-height: 1; }
        #sideHint { font-size: 12px; color: #9eb6a5; line-height: 1.4; }
        #sideHeading { color: #c4dd95; font-size: 12px; font-weight: 800; }
        #sourceName { color: #d1ddcd; font-size: 12px; }
        #powered { color: #85a096; font-size: 10px; padding-top: 8px; }
        #body { background: #f3f2e9; }
        #heading { color: #183629; font-size: 28px; font-weight: 900; }
        #subheading { color: #668075; font-size: 12px; }
        #version { color: #42653e; background: #e0edcb; border-radius: 12px; padding: 9px 14px; font-size: 11px; font-weight: 800; }
        #library, #inspector { background: #fffefa; border: 1px solid #dedfd0; border-radius: 16px; }
        #library QLabel, #inspector QLabel, #inspector QScrollArea, #fieldsPage, #fieldGroup { background: transparent; }
        #panelHeading { font-size: 15px; font-weight: 800; color: #30483c; }
        #entityName { font-size: 27px; font-weight: 900; color: #183629; }
        #entityKind { color: #7a8d7c; font-size: 12px; }
        #idBadge { color: #396741; background: #e7f0d5; border-radius: 10px; padding: 6px 10px; font-weight: 800; }
        #fieldLabel { color: #566e5d; font-size: 12px; font-weight: 700; }
        QLineEdit, QSpinBox { background: #f8f9f3; color: #1c3428; border: 1px solid #d6dfd2; border-radius: 9px; padding: 9px 11px; min-height: 22px; }
        QLineEdit:focus, QSpinBox:focus { border: 2px solid #5f9c58; }
        QListWidget { border: 0; outline: none; background: transparent; }
        #catalog::item { padding: 11px 10px; margin: 2px 0; border-radius: 9px; }
        #catalog::item:selected { background: #e1edd4; color: #1c5635; }
        #catalog::item:hover:!selected { background: #f0f5eb; }
        #queue { background: #132b27; color: #dcebd7; }
        #queue::item { padding: 8px 4px; border-bottom: 1px solid #2a4940; }
        QPushButton { border-radius: 9px; padding: 11px 13px; font-weight: 800; }
        QPushButton:disabled { background: #e3e8df; color: #8a9d8e; }
        #sideButton { background: #29493c; color: #f4f6e7; text-align: left; }
        #sideButton:hover { background: #355d4a; }
        #removeButton { background: transparent; border: 1px solid #45665a; color: #c2d3c4; }
        #removeButton:hover { background: #29493c; }
        #exportButton { background: #f4c867; color: #29402c; padding: 15px; font-size: 14px; }
        #exportButton:hover { background: #ffda84; }
        #segment, #segmentActive { padding: 9px; }
        #segment { background: #f0f2e9; color: #708475; }
        #segmentActive { background: #275d3d; color: #ffffff; }
        #primaryButton { color: #ffffff; background: #27734a; padding: 14px; }
        #primaryButton:hover { background: #338a59; }
        #outlineButton { color: #2e6844; background: #fffefa; border: 1px solid #98b29a; }
        #outlineButton:hover { background: #ecf5e6; }
        #sidebar QCheckBox { color: #eef3dc; background: transparent; spacing: 8px; }
        QCheckBox::indicator { width: 18px; height: 18px; }
        #status { color: #718477; font-size: 12px; }
        QProgressBar { background: #d7e1d6; border: 0; border-radius: 4px; height: 7px; }
        QProgressBar::chunk { background: #3a8750; border-radius: 4px; }
        QSplitter::handle { background: transparent; width: 12px; }
        """)

    def _ready(self, ready: bool):
        for widget in (self.search, self.list, self.save_button, self.copy_button, self.bulk_button, self.unlock):
            widget.setEnabled(ready)
        self.undo_bulk_button.setEnabled(ready and self._bulk_backup is not None)
        keys = PLANT_KEYS if self.kind == "plant" else ZOMBIE_KEYS
        self.name.setEnabled(ready and bool(self.project) and keys.count(keys[self.index]) == 1)
        self.export_button.setEnabled(ready and bool(self.project and (self.project.changes or self.project.unlock_all)))

    def _choose(self):
        path, _ = QFileDialog.getOpenFileName(self, "PvZ 설치본 선택", str(Path.home() / "Downloads"), "Android 설치본 (*.apks *.apk)")
        if path:
            self.open_source(Path(path))

    def open_source(self, path: Path):
        try:
            project = Project(path)
        except Exception as exc:
            QMessageBox.critical(self, "설치본을 열 수 없음", str(exc))
            return
        self.project = project
        self._bulk_backup = None
        self.project.unlock_all = self.unlock.isChecked()
        self.source_label.setText(path.name)
        self.source_label.setToolTip(str(path))
        self.subtitle.setText("식물 53종 · 좀비 33종 · ARM64")
        self.status.setText("설치본을 읽었습니다")
        self._populate()
        self._queue()
        self._ready(True)

    def _kind(self, kind: str):
        self.kind = kind
        self.plants_button.setObjectName("segmentActive" if kind == "plant" else "segment")
        self.zombies_button.setObjectName("segmentActive" if kind == "zombie" else "segment")
        for button in (self.plants_button, self.zombies_button):
            button.style().unpolish(button)
            button.style().polish(button)
        self.search.clear()
        self._populate()

    def _populate(self):
        self.list.clear()
        if not self.project:
            return
        count = PLANT_COUNT if self.kind == "plant" else ZOMBIE_COUNT
        term = self.search.text().lower().strip()
        for index in range(count):
            name = self.project.name(self.kind, index)
            if term and term not in name.lower() and term not in str(index) and term not in self.project.key(self.kind, index).lower():
                continue
            item = QListWidgetItem(f"{name}     #{index:02d}")
            item.setData(Qt.ItemDataRole.UserRole, index)
            self.list.addItem(item)
        if self.list.count():
            self.list.setCurrentRow(0)

    def _selected(self, current, _previous):
        if not current or not self.project:
            return
        self.index = current.data(Qt.ItemDataRole.UserRole)
        self.entity_name.setText(self.project.name(self.kind, self.index))
        self.entity_kind.setText("식물 정의" if self.kind == "plant" else "좀비 등장 정의")
        self.id_badge.setText(f"#{self.index:02d}")
        change = self.project.changes.get((self.kind, self.index))
        self.name.setText(change.name if change and change.name else "")
        shared_name = (PLANT_KEYS if self.kind == "plant" else ZOMBIE_KEYS).count(self.project.key(self.kind, self.index)) > 1
        self.name.setEnabled(not shared_name)
        self.name.setPlaceholderText("다른 슬롯과 공유하는 이름" if shared_name else "비워두면 원본 이름 유지")
        while self.grid.count():
            item = self.grid.takeAt(0)
            if item.widget():
                item.widget().deleteLater()
        self.inputs.clear()
        specs = PLANT_FIELDS if self.kind == "plant" else ZOMBIE_FIELDS
        values = self.project.values(self.kind, self.index)
        for position, (key, (_offset, label, minimum, maximum)) in enumerate(specs.items()):
            group = QFrame(objectName="fieldGroup")
            layout = QVBoxLayout(group)
            layout.setContentsMargins(0, 0, 0, 0)
            layout.setSpacing(6)
            title = QLabel(label, objectName="fieldLabel")
            spin = QSpinBox()
            spin.setButtonSymbols(QSpinBox.ButtonSymbols.NoButtons)
            spin.setRange(minimum, maximum)
            spin.setValue(values[key])
            if self.kind == "plant" and self.index == 0 and key == "action":
                spin.setToolTip("50프레임 미만에서는 발사 애니메이션 중복 시작을 막는 패치가 APK에 자동 적용됩니다.")
            elif key == "damage_percent":
                spin.setSuffix(" %")
                spin.setToolTip("100%는 원본 피해량입니다. 공격하지 않는 식물에는 적용할 피해가 없습니다.")
            layout.addWidget(title)
            layout.addWidget(spin)
            self.inputs[key] = spin
            self.grid.addWidget(group, position // 2, position % 2)
        self.grid.setRowStretch(3, 1)

    def _save(self):
        if not self.project:
            return
        try:
            fields = {key: box.value() for key, box in self.inputs.items()}
            if self.kind == "plant":
                if fields["health"] == default_health(self.index):
                    fields.pop("health")
                if fields["damage_percent"] == 100:
                    fields.pop("damage_percent")
            self.project.set_change(Change(self.kind, self.index, fields, self.name.text().strip()))
        except Exception as exc:
            QMessageBox.warning(self, "변경 저장 실패", str(exc))
            return
        self._bulk_backup = None
        self.status.setText(f"#{self.index:02d} 변경을 대기열에 저장했습니다")
        self._queue()
        self._ready(True)

    def _copy(self):
        if not self.project:
            return
        maximum = PLANT_COUNT - 1 if self.kind == "plant" else ZOMBIE_COUNT - 1
        target, ok = QInputDialog.getInt(self, "다른 슬롯으로 복제", "덮어쓸 기존 슬롯 번호", min(self.index + 1, maximum), 0, maximum)
        if not ok:
            return
        if target == self.index:
            QMessageBox.warning(self, "같은 슬롯", "원본과 다른 슬롯을 선택하세요.")
            return
        keys = PLANT_KEYS if self.kind == "plant" else ZOMBIE_KEYS
        if keys.count(keys[target]) > 1:
            name = ""
        else:
            name, ok = QInputDialog.getText(self, "표시 이름", "복제본의 표시 이름", text=f"{self.project.name(self.kind, self.index)} Custom")
            if not ok:
                return
        change = Change(self.kind, target, {key: box.value() for key, box in self.inputs.items()}, name.strip(), self.index)
        try:
            self.project.set_change(change)
        except Exception as exc:
            QMessageBox.warning(self, "복제 실패", str(exc))
            return
        self._bulk_backup = None
        self.status.setText(f"#{target:02d} 슬롯에 복제 설정을 저장했습니다")
        self._queue()
        self._populate()
        self._ready(True)

    def _bulk(self):
        if not self.project:
            return
        dialog = BulkDialog(self.project, self)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        selected = dialog.selected_fields()
        self._bulk_backup = self.project.changes.copy()
        changed = 0
        for kind, fields in selected.items():
            if not fields:
                continue
            count = PLANT_COUNT if kind == "plant" else ZOMBIE_COUNT
            for index in range(count):
                previous = self.project.changes.get((kind, index))
                merged = previous.fields.copy() if previous else {}
                merged.update(fields)
                self.project.set_change(Change(kind, index, merged,
                    previous.name if previous else "", previous.copied_from if previous else None))
                changed += 1
        self.status.setText(f"{changed}개 슬롯에 선택 항목을 적용했습니다")
        self._queue()
        self._populate()
        self._ready(True)

    def _undo_bulk(self):
        if not self.project or self._bulk_backup is None:
            return
        self.project.changes = self._bulk_backup
        self._bulk_backup = None
        self.status.setText("직전 일괄 적용을 되돌렸습니다")
        self._queue()
        self._populate()
        self._ready(True)

    def _unlock(self, checked: bool):
        if self.project:
            self.project.unlock_all = checked
            self._ready(True)
            self._queue()

    def _queue(self):
        self.queue.clear()
        if not self.project:
            return
        for (kind, index), change in sorted(self.project.changes.items()):
            label = "식물" if kind == "plant" else "좀비"
            item = QListWidgetItem(f"{label} #{index:02d}  {self.project.name(kind, index)}")
            item.setData(Qt.ItemDataRole.UserRole, (kind, index))
            self.queue.addItem(item)
        if self.project.unlock_all:
            self.queue.addItem("식물 처음부터 사용")

    def _remove(self):
        if not self.project or not self.queue.currentItem():
            return
        key = self.queue.currentItem().data(Qt.ItemDataRole.UserRole)
        if key:
            self.project.changes.pop(tuple(key), None)
        else:
            self.unlock.setChecked(False)
        self._bulk_backup = None
        self._queue()
        self._populate()
        self._ready(True)

    def _export(self):
        if not self.project:
            return
        default = Path.home() / "Desktop" / "PvZ-FREE-3.19.0-Custom.apk"
        path, _ = QFileDialog.getSaveFileName(self, "단일 APK 저장", str(default), "Android APK (*.apk)")
        if not path:
            return
        self._ready(False)
        self.open_button.setEnabled(False)
        self.progress.show()
        self.thread = QThread(self)
        self.task = ExportTask(self.project, Path(path))
        self.task.moveToThread(self.thread)
        self.thread.started.connect(self.task.run)
        self.task.progress.connect(self.status.setText)
        self.task.done.connect(self._exported)
        self.task.failed.connect(self._failed)
        self.task.finished.connect(self.thread.quit)
        self.task.finished.connect(self.task.deleteLater)
        self.thread.finished.connect(self.thread.deleteLater)
        self.thread.finished.connect(self._finished)
        self.thread.start()

    def _exported(self, path: str):
        self.status.setText(f"APK 완성 · {Path(path).name}")
        QMessageBox.information(self, "APK 완성", f"서명된 단일 APK를 만들었습니다.\n\n{path}\n\n원본 앱과 서명이 달라 설치 전에 원본 앱 데이터 백업이 필요합니다.")

    def _failed(self, message: str):
        self.status.setText("APK 생성 실패")
        QMessageBox.critical(self, "APK 생성 실패", message)

    def _finished(self):
        self.progress.hide()
        self.open_button.setEnabled(True)
        self._ready(self.project is not None)
        self.thread = None
        self.task = None

    def closeEvent(self, event):
        if self.thread and self.thread.isRunning():
            event.ignore()
            return
        super().closeEvent(event)


def main() -> int:
    app = QApplication(sys.argv)
    app.setStyle("Fusion")
    font = Path("C:/Windows/Fonts/malgun.ttf")
    if font.exists():
        QFontDatabase.addApplicationFont(str(font))
    app.setFont(QFont("Malgun Gothic", 10))
    app.setWindowIcon(icon())
    window = Window()
    window.show()
    if len(sys.argv) >= 3 and sys.argv[1] == "--self-check":
        window.open_source(Path(sys.argv[2]))
        app.processEvents()
        if len(sys.argv) >= 4:
            window.grab().save(sys.argv[3])
        if len(sys.argv) >= 5 and window.project:
            window.project.set_change(Change("plant", 0, {"cost": 25}))
            window.project.export(Path(sys.argv[4]))
        window.close()
        return 0
    return app.exec()


if __name__ == "__main__":
    raise SystemExit(main())
