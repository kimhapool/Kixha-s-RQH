"""Battle Cats Unit Studio desktop interface."""

from __future__ import annotations

from pathlib import Path
from tempfile import TemporaryDirectory
import shutil
import sys
import traceback

from PySide6.QtCore import QObject, QThread, Qt, Signal, QPoint, QSize, QRect
from PySide6.QtGui import QColor, QFont, QFontDatabase, QIcon, QPainter, QPainterPath, QPen, QPixmap
from PySide6.QtWidgets import (QApplication, QCheckBox, QComboBox, QFileDialog, QFrame,
    QGridLayout, QHBoxLayout, QLabel, QLineEdit, QListWidget, QListWidgetItem,
    QMainWindow, QMessageBox, QProgressBar, QPushButton, QScrollArea, QSpinBox,
    QSplitter, QStyledItemDelegate, QStyle, QTabWidget, QVBoxLayout, QWidget)

from abilities import ABILITIES
from core import Change, FIELDS, Project, pull_installed


LABELS = {
    "hp": "체력", "attack_1_damage": "공격력", "attack_interval": "공격 간격 (프레임)", "speed": "이동 속도",
    "attack_range": "사거리", "cost": "생산 비용", "recharge_time": "재생산 시간",
}
RARITY = ("기본", "EX", "레어", "슈퍼 레어", "울트라 슈퍼 레어", "레전드 레어")


class CatalogDelegate(QStyledItemDelegate):
    """Compact printed-index rows for the character library."""

    def sizeHint(self, _option, _index):
        return QSize(0, 45)

    def paint(self, painter, option, index):
        painter.save()
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        selected = bool(option.state & QStyle.StateFlag.State_Selected)
        hovered = bool(option.state & QStyle.StateFlag.State_MouseOver)
        rect = option.rect.adjusted(0, 2, -4, -2)
        background = QColor("#1C292D" if selected else "#EBEFE8" if hovered else "#F5F5EF")
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(background)
        painter.drawRoundedRect(rect, 3, 3)
        cat_id = index.data(Qt.ItemDataRole.UserRole)
        rarity = index.data(Qt.ItemDataRole.UserRole + 1) or 0
        palette = ("#AEC7B6", "#C4DAA4", "#81BDB0", "#8DAED3", "#CBA9DA", "#DBBF72")
        accent = QColor(palette[rarity] if 0 <= rarity < len(palette) else palette[0])
        painter.setBrush(accent if not selected else QColor("#D6F265"))
        painter.drawEllipse(rect.left() + 13, rect.center().y() - 3, 6, 6)
        id_font = QFont("Bahnschrift", 10)
        id_font.setBold(True)
        painter.setFont(id_font)
        painter.setPen(QColor("#D6F265" if selected else "#526B62"))
        painter.drawText(QRect(rect.left() + 28, rect.top(), 46, rect.height()), Qt.AlignmentFlag.AlignVCenter, f"{cat_id:03d}")
        name_font = QFont("Malgun Gothic", 10)
        name_font.setBold(selected)
        painter.setFont(name_font)
        painter.setPen(QColor("#FFFFFF" if selected else "#233536"))
        name_rect = QRect(rect.left() + 82, rect.top(), max(20, rect.width() - 94), rect.height())
        name = index.data(Qt.ItemDataRole.DisplayRole) or ""
        painter.drawText(name_rect, Qt.AlignmentFlag.AlignVCenter,
                         painter.fontMetrics().elidedText(name, Qt.TextElideMode.ElideRight, name_rect.width()))
        painter.restore()


def logo() -> QIcon:
    pixmap = QPixmap(256, 256)
    pixmap.fill(Qt.GlobalColor.transparent)
    painter = QPainter(pixmap)
    painter.setRenderHint(QPainter.RenderHint.Antialiasing)
    painter.scale(4, 4)
    painter.setBrush(QColor("#172A39"))
    painter.setPen(Qt.PenStyle.NoPen)
    painter.drawRoundedRect(1, 1, 62, 62, 16, 16)
    painter.setBrush(QColor("#C9F17A"))
    painter.drawPolygon([QPoint(16, 22), QPoint(19, 9), QPoint(31, 17)])
    painter.drawPolygon([QPoint(33, 17), QPoint(45, 9), QPoint(48, 22)])
    painter.drawEllipse(12, 13, 40, 38)
    painter.setBrush(QColor("#172A39"))
    painter.drawEllipse(24, 30, 5, 5)
    painter.drawEllipse(37, 30, 5, 5)
    painter.setPen(QColor("#172A39"))
    painter.drawArc(26, 32, 15, 12, 0, -180 * 16)
    painter.end()
    return QIcon(pixmap)


class AbilityBadge(QWidget):
    """Small, original pictogram for each editable ability family."""

    def __init__(self, key: str, group: str):
        super().__init__()
        self.key = key
        self.group = group
        self.setFixedSize(30, 30)
        self.setAccessibleName(f"{key} 아이콘")

    def paintEvent(self, _event):
        painter = QPainter(self)
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        colors = {
            "red": "#D45251", "floating": "#6E91CB", "black": "#3E4652",
            "metal": "#8A929C", "traitless": "#BDAE8F", "angel": "#D7AE50",
            "alien": "#5592B5", "zombie": "#6A9A6D", "relic": "#A79477",
            "aku": "#72509F", "witch": "#A35B80", "eva": "#986CB2",
        }
        trait = self.key.removeprefix("target_")
        color = QColor(colors.get(trait, "#3C7B55"))
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(QColor("#E3F1D5") if self.group != "대상 속성" else color.lighter(165))
        painter.drawRoundedRect(0, 0, 30, 30, 8, 8)
        painter.setPen(QPen(color, 2.1, Qt.PenStyle.SolidLine, Qt.PenCapStyle.RoundCap))
        painter.setBrush(Qt.BrushStyle.NoBrush)
        key = self.key
        if self.group == "대상 속성":
            painter.setBrush(color)
            painter.setPen(Qt.PenStyle.NoPen)
            painter.drawEllipse(8, 8, 14, 14)
        elif "wave" in key:
            path = QPainterPath()
            path.moveTo(4, 15)
            path.cubicTo(8, 5, 12, 25, 16, 15)
            path.cubicTo(20, 5, 24, 25, 27, 15)
            painter.drawPath(path)
        elif "freeze" in key:
            painter.drawLine(15, 5, 15, 25)
            painter.drawLine(6, 10, 24, 20)
            painter.drawLine(6, 20, 24, 10)
        elif "slow" in key or "duration" in key:
            painter.drawEllipse(6, 6, 18, 18)
            painter.drawLine(15, 15, 15, 9)
            painter.drawLine(15, 15, 20, 18)
        elif "knockback" in key or "warp" in key:
            painter.drawLine(5, 15, 24, 15)
            painter.drawLine(18, 9, 24, 15)
            painter.drawLine(18, 21, 24, 15)
        elif "surge" in key or "explosion" in key or "crit" in key or "savage" in key:
            for x1, y1, x2, y2 in ((15, 4, 15, 26), (4, 15, 26, 15),
                                    (7, 7, 23, 23), (7, 23, 23, 7)):
                painter.drawLine(x1, y1, x2, y2)
        elif "immunity" in key or "blocker" in key or "resistant" in key or "tough" in key:
            path = QPainterPath()
            path.moveTo(15, 4)
            path.lineTo(24, 8)
            path.lineTo(22, 20)
            path.lineTo(15, 26)
            path.lineTo(8, 20)
            path.lineTo(6, 8)
            path.closeSubpath()
            painter.drawPath(path)
        else:
            family = key.split("_")[0][:2].upper()
            font = painter.font()
            font.setFamily("Arial")
            font.setPointSize(8)
            font.setBold(True)
            painter.setFont(font)
            painter.drawText(self.rect(), Qt.AlignmentFlag.AlignCenter, family)
        painter.end()


class HeroBanner(QFrame):
    """Printed-art header with an illustration that scales to the available width."""

    def __init__(self):
        super().__init__()
        self.setObjectName("hero")
        self.setFixedHeight(160)
        self.art = QPixmap(str(Path(__file__).resolve().parent / "assets" / "studio-ensemble.png"))

    def paintEvent(self, _event):
        painter = QPainter(self)
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        painter.fillRect(self.rect(), QColor("#1C292D"))
        path = QPainterPath()
        path.moveTo(self.width() * 0.73, 0)
        path.lineTo(self.width(), 0)
        path.lineTo(self.width(), self.height())
        path.lineTo(self.width() * 0.63, self.height())
        path.closeSubpath()
        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(QColor("#D6F265"))
        painter.drawPath(path)
        if not self.art.isNull():
            width = min(500, int(self.width() * 0.50))
            height = width * self.art.height() / self.art.width()
            painter.drawPixmap(QRect(self.width() - width, -18, width, int(height)), self.art)
        painter.end()


class Task(QObject):
    progress = Signal(str)
    done = Signal(object)
    failed = Signal(str)
    finished = Signal()

    def __init__(self, action):
        super().__init__()
        self.action = action

    def run(self):
        try:
            self.done.emit(self.action(self.progress.emit))
        except Exception as exc:
            self.failed.emit(f"{exc}\n\n{traceback.format_exc(limit=3)}")
        finally:
            self.finished.emit()


class Window(QMainWindow):
    def __init__(self):
        super().__init__()
        self.project: Project | None = None
        self.selected_id: int | None = None
        self.worker: Task | None = None
        self.thread: QThread | None = None
        self.setWindowTitle("냥코대전쟁 캐릭터 스튜디오")
        self.setWindowIcon(logo())
        self.resize(1400, 860)
        self.setMinimumSize(1080, 700)
        self._build()
        self._style()
        self._enabled(False)

    def _build(self):
        root = QWidget()
        self.setCentralWidget(root)
        row = QHBoxLayout(root)
        row.setContentsMargins(0, 0, 0, 0)
        row.setSpacing(0)

        sidebar = QFrame()
        sidebar.setObjectName("sidebar")
        sidebar.setFixedWidth(282)
        side = QVBoxLayout(sidebar)
        side.setContentsMargins(24, 26, 24, 20)
        side.setSpacing(12)
        brand_row = QHBoxLayout()
        brand_icon = QLabel()
        brand_icon.setPixmap(logo().pixmap(42, 42))
        brand_icon.setFixedSize(52, 52)
        brand_icon.setAlignment(Qt.AlignmentFlag.AlignCenter)
        brand_row.addWidget(brand_icon)
        brand = QLabel("CAT UNIT\nSTUDIO")
        brand.setObjectName("brand")
        brand.setMinimumHeight(52)
        brand_row.addWidget(brand)
        brand_row.addStretch()
        side.addLayout(brand_row)
        subtitle = QLabel("냥코대전쟁 · 한국판 16.0.0")
        subtitle.setObjectName("sideSecondary")
        side.addWidget(subtitle)
        side.addSpacing(31)
        section = QLabel("프로젝트")
        section.setObjectName("sideSection")
        side.addWidget(section)
        self.source_label = QLabel("소스를 선택하세요")
        self.source_label.setWordWrap(True)
        self.source_label.setObjectName("sourceLabel")
        side.addWidget(self.source_label)
        self.open_button = QPushButton("＋   APK / APKS 열기")
        self.open_button.setObjectName("sideButton")
        self.open_button.setMinimumHeight(44)
        self.open_button.clicked.connect(self._choose_source)
        side.addWidget(self.open_button)
        self.device_button = QPushButton("USB   설치된 앱 가져오기")
        self.device_button.setObjectName("sideButton")
        self.device_button.setMinimumHeight(44)
        self.device_button.clicked.connect(self._from_device)
        side.addWidget(self.device_button)
        side.addSpacing(16)
        options_label = QLabel("게임 추가 옵션")
        options_label.setObjectName("sideSection")
        side.addWidget(options_label)
        self.shop_toggle = QCheckBox("울트라 하이퍼 상점")
        self.shop_toggle.setObjectName("shopToggle")
        self.shop_toggle.setChecked(True)
        self.shop_toggle.toggled.connect(self._shop_changed)
        side.addWidget(self.shop_toggle)
        self.shop_count_label = QLabel("기본 켜짐 · APK 생성 시 적용")
        self.shop_count_label.setObjectName("sideSecondary")
        side.addWidget(self.shop_count_label)
        side.addSpacing(12)
        gacha_label = QLabel("뽑기 설정")
        gacha_label.setObjectName("sideSection")
        side.addWidget(gacha_label)
        self.gacha_toggle = QCheckBox("티켓 뽑기 배너 추가")
        self.gacha_toggle.setObjectName("shopToggle")
        self.gacha_toggle.setToolTip("보상 목록이 들어 있는 티켓 배너만 활성화합니다.")
        self.gacha_toggle.setChecked(True)
        self.gacha_toggle.toggled.connect(self._gacha_changed)
        side.addWidget(self.gacha_toggle)
        side.addSpacing(18)
        queue_label = QLabel("변경 대기열")
        queue_label.setObjectName("sideSection")
        side.addWidget(queue_label)
        self.queue = QListWidget()
        self.queue.setObjectName("queue")
        side.addWidget(self.queue, 1)
        remove = QPushButton("선택 항목 제거")
        remove.setObjectName("removeButton")
        remove.setMinimumHeight(42)
        remove.clicked.connect(self._remove_change)
        side.addWidget(remove)
        side.addSpacing(10)
        self.export_button = QPushButton("APK 만들기  ↗")
        self.export_button.setObjectName("exportButton")
        self.export_button.setMinimumHeight(52)
        self.export_button.clicked.connect(self._export)
        side.addWidget(self.export_button)
        powered = QLabel("Powered By Kixha")
        powered.setAlignment(Qt.AlignmentFlag.AlignCenter)
        powered.setObjectName("powered")
        side.addWidget(powered)
        row.addWidget(sidebar)

        body = QWidget()
        content = QVBoxLayout(body)
        content.setContentsMargins(30, 27, 30, 22)
        content.setSpacing(15)
        hero = HeroBanner()
        self.hero = hero
        hero_content = QHBoxLayout(hero)
        hero_content.setContentsMargins(28, 18, 28, 17)
        titles = QVBoxLayout()
        titles.setSpacing(5)
        heading = QLabel("캐릭터 편집")
        heading.setObjectName("heading")
        titles.addWidget(heading)
        self.count_label = QLabel("APK를 열면 캐릭터 목록이 표시됩니다")
        self.count_label.setObjectName("secondary")
        titles.addWidget(self.count_label)
        titles.addStretch()
        hero_content.addLayout(titles)
        hero_content.addStretch()
        content.addWidget(hero)

        splitter = QSplitter(Qt.Orientation.Horizontal)
        splitter.setChildrenCollapsible(False)
        library = QFrame()
        library.setObjectName("panel")
        lib = QVBoxLayout(library)
        lib.setContentsMargins(20, 21, 20, 19)
        lib.setSpacing(14)
        lib_title = QLabel("캐릭터 라이브러리")
        lib_title.setObjectName("panelTitle")
        lib.addWidget(lib_title)
        self.search = QLineEdit()
        self.search.setPlaceholderText("이름 또는 ID 검색")
        self.search.textChanged.connect(self._filter)
        lib.addWidget(self.search)
        self.cat_list = QListWidget()
        self.cat_list.setObjectName("cats")
        self.cat_list.setItemDelegate(CatalogDelegate(self.cat_list))
        self.cat_list.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        self.cat_list.setTextElideMode(Qt.TextElideMode.ElideRight)
        self.cat_list.currentItemChanged.connect(self._select)
        lib.addWidget(self.cat_list, 1)
        splitter.addWidget(library)

        inspector = QFrame()
        inspector.setObjectName("panel")
        panel = QVBoxLayout(inspector)
        panel.setContentsMargins(26, 19, 26, 21)
        panel.setSpacing(10)
        inspector_title = QLabel("캐릭터 속성")
        inspector_title.setObjectName("panelTitle")
        panel.addWidget(inspector_title)
        self.id_label = QLabel("캐릭터를 선택하세요")
        self.id_label.setObjectName("selectionTitle")
        panel.addWidget(self.id_label)
        self.rarity_label = QLabel(" ")
        self.rarity_label.setObjectName("secondary")
        panel.addWidget(self.rarity_label)
        editor_fields = QHBoxLayout()
        editor_fields.setSpacing(14)
        name_cell = QVBoxLayout()
        name_cell.setSpacing(5)
        name_cell.addWidget(QLabel("표시 이름"))
        self.name = QLineEdit()
        self.name.setPlaceholderText("캐릭터 이름")
        name_cell.addWidget(self.name)
        editor_fields.addLayout(name_cell, 3)
        form_cell = QVBoxLayout()
        form_cell.setSpacing(5)
        form_cell.addWidget(QLabel("진화 형태"))
        self.form = QComboBox()
        self.form.addItems(["1형태", "2형태", "3형태", "4형태"])
        self.form.currentIndexChanged.connect(self._form_changed)
        form_cell.addWidget(self.form)
        editor_fields.addLayout(form_cell, 1)
        panel.addLayout(editor_fields)
        self.tabs = QTabWidget()
        self.tabs.setObjectName("editorTabs")
        stats_scroll = QScrollArea()
        stats_scroll.setWidgetResizable(True)
        stats_scroll.setFrameShape(QFrame.Shape.NoFrame)
        stats_scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        stats_page = QWidget()
        stats_panel = QVBoxLayout(stats_page)
        stats_panel.setContentsMargins(6, 12, 6, 6)
        grid = QGridLayout()
        grid.setHorizontalSpacing(20)
        grid.setVerticalSpacing(14)
        self.inputs: dict[str, QSpinBox] = {}
        for i, key in enumerate(FIELDS):
            cell = QVBoxLayout()
            cell.setSpacing(6)
            label = QLabel(LABELS[key])
            label.setObjectName("fieldLabel")
            cell.addWidget(label)
            box = QSpinBox()
            box.setRange(0, 999_999_999)
            box.setButtonSymbols(QSpinBox.ButtonSymbols.NoButtons)
            cell.addWidget(box)
            self.inputs[key] = box
            grid.addLayout(cell, i // 2, i % 2)
        stats_panel.addLayout(grid)
        stats_panel.addStretch()
        stats_scroll.setWidget(stats_page)
        self.tabs.addTab(stats_scroll, "능력치")
        self.ability_inputs: dict[str, QCheckBox | QSpinBox] = {}
        groups = (
            ("속성", "대상 속성"),
            ("특성", "전투 특성"),
            ("효과", "공격 효과"),
            ("내성", "내성·무효"),
            ("타격", "공격별 설정"),
        )
        for title, group in groups:
            scroll = QScrollArea()
            scroll.setWidgetResizable(True)
            scroll.setFrameShape(QFrame.Shape.NoFrame)
            scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
            page = QWidget()
            layout = QGridLayout(page)
            layout.setContentsMargins(5, 10, 5, 12)
            layout.setHorizontalSpacing(12)
            layout.setVerticalSpacing(9)
            entries = [entry for entry in ABILITIES if entry.group == group]
            columns = 1 if group == "공격 효과" else 2
            for i, ability in enumerate(entries):
                card = QFrame()
                card.setObjectName("abilityCard")
                card_row = QHBoxLayout(card)
                card_row.setContentsMargins(8, 7, 9, 7)
                card_row.setSpacing(8)
                icon = AbilityBadge(ability.key, group)
                card_row.addWidget(icon)
                if ability.kind == "bool":
                    control = QCheckBox(ability.label)
                    card_row.addWidget(control, 1)
                else:
                    label = QLabel(ability.label)
                    label.setObjectName("abilityLabel")
                    card_row.addWidget(label, 1)
                    control = QSpinBox()
                    control.setRange(ability.low, ability.high)
                    control.setButtonSymbols(QSpinBox.ButtonSymbols.NoButtons)
                    control.setFixedWidth(90)
                    if ability.unit:
                        control.setSuffix(ability.unit)
                    card_row.addWidget(control)
                self.ability_inputs[ability.key] = control
                layout.addWidget(card, i // columns, i % columns)
            layout.setRowStretch((len(entries) + columns - 1) // columns, 1)
            scroll.setWidget(page)
            self.tabs.addTab(scroll, title)
            self.tabs.setTabToolTip(self.tabs.count() - 1, group)
        panel.addWidget(self.tabs, 1)
        self.save_button = QPushButton("이 캐릭터 변경 저장")
        self.save_button.setObjectName("primaryButton")
        self.save_button.clicked.connect(self._save_change)
        panel.addWidget(self.save_button)
        self.clone_button = QPushButton("복제해서 새 캐릭터 추가")
        self.clone_button.setObjectName("outlineButton")
        self.clone_button.clicked.connect(self._clone)
        panel.addWidget(self.clone_button)
        splitter.addWidget(inspector)
        splitter.setSizes([430, 560])
        content.addWidget(splitter, 1)
        status = QHBoxLayout()
        self.status_label = QLabel("준비됨")
        self.status_label.setObjectName("secondary")
        status.addWidget(self.status_label)
        status.addStretch()
        self.progress_bar = QProgressBar()
        self.progress_bar.setFixedWidth(150)
        self.progress_bar.setRange(0, 0)
        self.progress_bar.hide()
        status.addWidget(self.progress_bar)
        content.addLayout(status)
        row.addWidget(body, 1)

    def resizeEvent(self, event):
        if hasattr(self, "hero"):
            desired = 115 if self.height() < 760 else 160
            if self.hero.height() != desired:
                self.hero.setFixedHeight(desired)
        super().resizeEvent(event)

    def _style(self):
        from theme import STYLE
        self.setStyleSheet(STYLE)

    def _enabled(self, ready: bool):
        for widget in (self.search, self.cat_list, self.name, self.form, self.tabs):
            widget.setEnabled(ready)
        self.save_button.setEnabled(ready and self.selected_id is not None)
        self.clone_button.setEnabled(ready and self.selected_id is not None and
            self.form.currentIndex() == 0 and bool(self.project and self.project.vacant_ids()))
        self.export_button.setEnabled(ready and bool(self.project and
            (self.project.changes or self.project.shop_enabled or self.project.gacha_enabled)))

    def _task(self, action, on_done):
        self.open_button.setEnabled(False)
        self.device_button.setEnabled(False)
        self._enabled(False)
        self.progress_bar.show()
        self.thread = QThread(self)
        self.worker = Task(action)
        self.worker.moveToThread(self.thread)
        self.thread.started.connect(self.worker.run)
        self.worker.progress.connect(self._progress)
        self.worker.done.connect(on_done)
        self.worker.failed.connect(self._error)
        self.worker.finished.connect(self.thread.quit)
        self.worker.finished.connect(self.worker.deleteLater)
        self.thread.finished.connect(self.thread.deleteLater)
        self.thread.finished.connect(self._task_finished)
        self.thread.start()

    def _task_finished(self):
        self.progress_bar.hide()
        self.open_button.setEnabled(True)
        self.device_button.setEnabled(True)
        self._enabled(self.project is not None)
        self.thread = None
        self.worker = None

    def _progress(self, message: str):
        self.status_label.setText(message)

    def _error(self, message: str):
        self.status_label.setText("오류가 발생했습니다")
        QMessageBox.critical(self, "작업 실패", message)

    def _choose_source(self):
        path, _ = QFileDialog.getOpenFileName(self, "게임 설치본 선택", str(Path.home() / "Downloads"),
            "Android 설치본 (*.apks *.apk)")
        if path:
            self._open_source(Path(path))

    def _open_source(self, path: Path):
        self._task(lambda p: Project(path, p), self._loaded)

    def _from_device(self):
        candidate = Path(__file__).resolve().parent / "tools" / "android" / "adb.exe"
        adb = candidate if candidate.exists() else shutil.which("adb")
        if not adb:
            QMessageBox.warning(self, "ADB 없음", "Android 플랫폼 도구를 찾지 못했습니다.")
            return
        def pull(progress):
            with TemporaryDirectory(prefix="bcunit-device-") as temp:
                path = pull_installed(Path(adb), Path(temp) / "installed.apks", progress)
                return Project(path, progress)
        self._task(pull, self._loaded)

    def _loaded(self, project: Project):
        if self.project:
            self.project.close()
        self.project = project
        self.project.shop_enabled = self.shop_toggle.isChecked()
        self.project.gacha_enabled = self.gacha_toggle.isChecked()
        self.shop_count_label.setText(f"{len(project.shop.offers)}종 아이템 · 반복 구매" if project.shop else "상점 데이터 없음")
        self.selected_id = None
        from PySide6.QtCore import Qt as _Qt
        self.source_label.setText(self.source_label.fontMetrics().elidedText(
            project.source.name, _Qt.TextElideMode.ElideMiddle, self.source_label.width()))
        self.source_label.setToolTip(str(project.source))
        self.count_label.setText(f"{len(project.catalog)}개 캐릭터 · {len(project.vacant_ids())}개 빈 슬롯")
        self._filter()
        self._refresh_queue()
        self._enabled(True)

    def _filter(self):
        self.cat_list.clear()
        if not self.project:
            return
        query = self.search.text().lower().strip()
        for info in self.project.catalog:
            if not info.available or not info.name:
                continue
            if query and query not in info.name.lower() and query not in str(info.cat_id):
                continue
            item = QListWidgetItem(info.name)
            item.setSizeHint(QSize(0, 44))
            item.setData(Qt.ItemDataRole.UserRole, info.cat_id)
            item.setData(Qt.ItemDataRole.UserRole + 1, info.rarity)
            self.cat_list.addItem(item)

    def _select(self, current, _previous):
        if not current or not self.project:
            return
        self.selected_id = current.data(Qt.ItemDataRole.UserRole)
        info = self.project.catalog[self.selected_id]
        self.id_label.setText(info.name)
        rarity = RARITY[info.rarity] if 0 <= info.rarity < len(RARITY) else str(info.rarity)
        self.rarity_label.setText(f"ID {info.cat_id:03d}   ·   {rarity}")
        self.name.setText(info.name)
        for i in range(self.form.count()):
            try:
                self.project.get_stats(self.selected_id, i)
                enabled = True
            except ValueError:
                enabled = False
            self.form.model().item(i).setEnabled(enabled)
        self.form.blockSignals(True)
        self.form.setCurrentIndex(0)
        self.form.blockSignals(False)
        self._form_changed()
        self._enabled(True)

    def _form_changed(self):
        if self.project is None or self.selected_id is None:
            return
        try:
            values = self.project.get_stats(self.selected_id, self.form.currentIndex())
            abilities = self.project.get_abilities(self.selected_id, self.form.currentIndex())
        except ValueError:
            values = {key: 0 for key in FIELDS}
            abilities = {entry.key: False if entry.kind == "bool" else 0 for entry in ABILITIES}
        for key, value in values.items():
            self.inputs[key].setValue(value)
        for key, value in abilities.items():
            control = self.ability_inputs[key]
            if isinstance(control, QCheckBox):
                control.setChecked(bool(value))
            else:
                control.setValue(int(value))
        self.clone_button.setEnabled(self.selected_id is not None and self.form.currentIndex() == 0
            and bool(self.project.vacant_ids()))

    def _save_change(self):
        if self.project is None or self.selected_id is None:
            return
        try:
            change = Change(self.selected_id, self.selected_id, self.name.text().strip(),
                {key: box.value() for key, box in self.inputs.items()}, self.form.currentIndex(),
                self._ability_values())
            self.project.add_change(change)
            self._sync_normalized_abilities(change)
            self._refresh_queue()
            self.status_label.setText("변경 대기열에 저장했습니다")
        except Exception as exc:
            self._error(str(exc))

    def _clone(self):
        if self.project is None or self.selected_id is None:
            return
        vacant = self.project.vacant_ids()
        if not vacant:
            QMessageBox.warning(self, "빈 슬롯 없음", "사용 가능한 새 캐릭터 슬롯이 없습니다.")
            return
        name = self.name.text().strip()
        if not name:
            QMessageBox.warning(self, "이름 필요", "새 캐릭터 이름을 입력하세요.")
            return
        try:
            change = Change(self.selected_id, vacant[0], name,
                {key: box.value() for key, box in self.inputs.items()}, 0,
                self._ability_values())
            self.project.add_change(change)
            self._sync_normalized_abilities(change)
            self._refresh_queue()
            self.status_label.setText(f"새 캐릭터 #{vacant[0]:03d} 추가 대기 중")
        except Exception as exc:
            self._error(str(exc))

    def _ability_values(self) -> dict[str, int | bool]:
        return {
            key: control.isChecked() if isinstance(control, QCheckBox) else control.value()
            for key, control in self.ability_inputs.items()
        }

    def _sync_normalized_abilities(self, change: Change) -> None:
        for key in ("wave_level", "surge_level"):
            control = self.ability_inputs[key]
            value = change.abilities.get(key)
            if isinstance(control, QSpinBox) and value is not None:
                control.setValue(int(value))

    def _refresh_queue(self):
        self.queue.clear()
        if not self.project:
            return
        for i, change in enumerate(self.project.changes):
            kind = "＋ 새 캐릭터" if change.is_clone else "✎ 능력치 수정"
            item = QListWidgetItem(f"{kind}\n{change.name or self.project.catalog[change.source_id].name}  #{change.destination_id:03d}")
            item.setData(Qt.ItemDataRole.UserRole, i)
            self.queue.addItem(item)
        self.export_button.setEnabled(bool(self.project.changes or self.project.shop_enabled or self.project.gacha_enabled))
        self.clone_button.setEnabled(self.form.currentIndex() == 0 and bool(self.project.vacant_ids()))

    def _remove_change(self):
        if self.project is None or self.queue.currentItem() is None:
            return
        index = self.queue.currentItem().data(Qt.ItemDataRole.UserRole)
        del self.project.changes[index]
        self._refresh_queue()

    def _shop_changed(self, checked: bool):
        if self.project is not None:
            self.project.shop_enabled = checked
            self._refresh_queue()
        self.shop_count_label.setText(
            f"{len(self.project.shop.offers)}종 아이템 · 반복 구매" if checked and self.project and self.project.shop
            else "원본 상점 유지" if not checked else "기본 켜짐 · APK 생성 시 적용")

    def _gacha_changed(self, checked: bool):
        if self.project is not None:
            self.project.gacha_enabled = checked
            self._refresh_queue()

    def _export(self):
        if self.project is None:
            return
        desktop = Path.home() / "Desktop"
        name = "BattleCats-KR-16.0.0-UltraHyper.apk" if self.project.shop_enabled or self.project.gacha_enabled else "BattleCats-KR-16.0.0-Custom.apk"
        default = desktop / name
        if default.resolve() == self.project.source.resolve():
            default = desktop / name.replace(".apk", "-Updated.apk")
        path, _ = QFileDialog.getSaveFileName(self, "APK 저장", str(default), "Android APK (*.apk)")
        if path:
            self._task(lambda p: self._export_action(Path(path), p), self._exported)

    def _export_action(self, path, progress):
        assert self.project is not None
        self.project.progress = progress
        return self.project.export(path)

    def _exported(self, path: Path):
        self.status_label.setText(f"APK 완성 · {path.name}")
        QMessageBox.information(self, "APK 완성",
            f"서명된 APK를 만들었습니다. 휴대폰에는 이 파일을 설치하세요.\n\n{path}\n\n"
            "공식 앱과는 서명이 다릅니다. 기존 공식 앱을 삭제하기 전에 저장 데이터를 백업하세요. "
            "새 캐릭터의 시작 보유 상태는 아직 보장되지 않습니다.")

    def closeEvent(self, event):
        if self.thread is not None and self.thread.isRunning():
            event.ignore()
            QMessageBox.information(self, "작업 중", "현재 작업이 끝난 뒤 종료할 수 있습니다.")
            return
        if self.project:
            self.project.close()
        super().closeEvent(event)


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "--self-check":
        import os
        os.environ["QT_QPA_PLATFORM"] = "offscreen"
        app = QApplication([])
        font = Path("C:/Windows/Fonts/malgun.ttf")
        if font.exists():
            QFontDatabase.addApplicationFont(str(font))
        app.setFont(QFont("Malgun Gothic", 10))
        window = Window()
        window.show()
        project = Project(Path(sys.argv[2]))
        window._loaded(project)
        window.cat_list.setCurrentRow(0)
        app.processEvents()
        if len(sys.argv) >= 4:
            window.grab().save(sys.argv[3])
        if len(sys.argv) >= 5:
            project.add_change(Change(0, project.vacant_ids()[0], "샘플냥코", {"hp": 12345}))
            project.export(Path(sys.argv[4]))
        window.close()
        return 0
    app = QApplication(sys.argv)
    malgun = Path("C:/Windows/Fonts/malgun.ttf")
    if malgun.exists():
        QFontDatabase.addApplicationFont(str(malgun))
    app.setFont(QFont("Malgun Gothic", 10))
    app.setStyle("Fusion")
    app.setWindowIcon(logo())
    window = Window()
    window.show()
    return app.exec()


if __name__ == "__main__":
    raise SystemExit(main())
