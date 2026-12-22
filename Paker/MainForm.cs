using System.Collections.Specialized;
using System.Diagnostics;
using Paker.Core;
using Paker.Core.Assistant;

namespace Paker;

/// <summary>Główne okno – przeglądanie archiwum jak folderu.</summary>
internal sealed class MainForm : Form
{
    private readonly ListView _list;
    private readonly ImageList _icons;
    private readonly TextBox _address;
    private readonly ToolStripStatusLabel _status, _format;
    private readonly Panel _welcome;
    private readonly Dictionary<string, ToolStripItem> _actions = new();
    private readonly ToolStrip _tools;
    private readonly int _iconPx;
    private NotifyIcon? _tray;

    private ArchiveContents? _archive;
    private long _archiveRevision;
    private string? _password;
    private string _folder = ""; // bieżący folder w archiwum ("" = korzeń)
    private Dictionary<string, List<ArchiveItem>> _children = new(StringComparer.OrdinalIgnoreCase);
    private int _sortColumn;
    private bool _sortDesc;

    public MainForm()
    {
        Text = Ui.AppName;
        Icon = Ui.AppIcon;
        AutoScaleMode = AutoScaleMode.None; // rozmiary liczone ręcznie wg DPI (LogicalToDeviceUnits)
        Font = new Font("Segoe UI", 9f);
        Size = LogicalToDeviceUnits(new Size(820, 524)); // zwarte okno, żeby dało się łatwo przeciągać pliki na pulpit
        MinimumSize = LogicalToDeviceUnits(new Size(640, 444));
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        KeyPreview = true;

        // ── menu ──
        var menu = new MenuStrip();
        var mFile = new ToolStripMenuItem(L.T("&Plik"));
        mFile.DropDownItems.Add(Item(L.T("Otwórz archiwum…"), Keys.Control | Keys.O, (_, _) => OpenDialog()));
        mFile.DropDownItems.Add(Item(L.T("Spakuj pliki…"), Keys.Control | Keys.N, (_, _) => PackFilesDialog()));
        mFile.DropDownItems.Add(Item(L.T("Spakuj folder…"), Keys.Control | Keys.Shift | Keys.N, (_, _) => PackFolderDialog()));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(Item(L.T("Wyślij plik na inne urządzenie…"), Keys.Control | Keys.Shift | Keys.S, (_, _) => SendFilesDialog()));
        mFile.DropDownItems.Add(Item(L.T("Odbierz plik z innego urządzenia…"), Keys.Control | Keys.Shift | Keys.R, (_, _) => ReceiveForm.Run(this, null)));
        mFile.DropDownItems.Add(Reg("sendArc", Item(L.T("Wyślij to archiwum na inne urządzenie"), Keys.None, (_, _) => { if (_archive != null) SendForm.Run(this, new[] { _archive.FilePath }); })));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(Reg("close", Item(L.T("Zamknij archiwum"), Keys.Control | Keys.W, (_, _) => CloseArchive())));
        mFile.DropDownItems.Add(Reg("props", Item(L.T("Właściwości archiwum"), Keys.Alt | Keys.Enter, (_, _) => ShowProperties())));
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add(Item(L.T("Wyjście"), Keys.Alt | Keys.F4, (_, _) => Close()));

        var mCmd = new ToolStripMenuItem(L.T("P&olecenia"));
        mCmd.DropDownItems.Add(Reg("extract", Item(L.T("Wypakuj do…"), Keys.Control | Keys.E, (_, _) => ExtractDialog(false))));
        mCmd.DropDownItems.Add(Reg("extractSel", Item(L.T("Wypakuj zaznaczone do…"), Keys.Control | Keys.Shift | Keys.E, (_, _) => ExtractDialog(true))));
        mCmd.DropDownItems.Add(Reg("extractHere", Item(L.T("Wypakuj obok archiwum"), Keys.None, (_, _) => ExtractNextTo())));
        mCmd.DropDownItems.Add(Reg("test", Item(L.T("Testuj archiwum"), Keys.Control | Keys.T, (_, _) => TestArchive())));
        mCmd.DropDownItems.Add(Reg("comment", Item(L.T("Opis archiwum…"), Keys.Control | Keys.D, (_, _) => EditComment())));
        mCmd.DropDownItems.Add(new ToolStripSeparator());
        mCmd.DropDownItems.Add(Reg("add", Item(L.T("Dodaj pliki do archiwum…"), Keys.Control | Keys.Shift | Keys.A, (_, _) => AddFilesDialog())));
        mCmd.DropDownItems.Add(Reg("delete", Item(L.T("Usuń zaznaczone z archiwum"), Keys.None, (_, _) => DeleteSelected())));
        mCmd.DropDownItems.Add(new ToolStripSeparator());
        mCmd.DropDownItems.Add(Reg("selectAll", Item(L.T("Zaznacz wszystko"), Keys.Control | Keys.A, (_, _) => SelectAll())));

        var mTools = new ToolStripMenuItem(L.T("&Narzędzia"));
        mTools.DropDownItems.Add(BuildLanguageMenu());
        mTools.DropDownItems.Add(BuildThemeMenu());
        // W wersji ze sklepu (MSIX) menu Eksploratora i skojarzenia zapewnia pakiet, a aktualizacje – Microsoft Store.
        if (!AppEnv.IsPackaged)
            mTools.DropDownItems.Add(Item(L.T("Ustawienia integracji z Windows…"), Keys.None, (_, _) => { using var f = new IntegrationForm(); f.ShowDialog(this); }));
        var mHelp = new ToolStripMenuItem(L.T("Pomo&c"));
        mHelp.DropDownItems.Add(Item(AssistantWords.For(L.Language).Title, Keys.None, (_, _) => ShowAssistant()));
        if (!AppEnv.IsPackaged)
        {
            mHelp.DropDownItems.Add(Item(L.T("Sprawdź aktualizacje…"), Keys.None, (_, _) => Updater.CheckManually(this)));
            var autoUpd = new ToolStripMenuItem(L.T("Sprawdzaj aktualizacje automatycznie")) { Checked = Updater.AutoCheck, CheckOnClick = true };
            autoUpd.CheckedChanged += (_, _) => Updater.AutoCheck = autoUpd.Checked;
            mHelp.DropDownItems.Add(autoUpd);
        }
        mHelp.DropDownItems.Add(Item(L.T("Jak przesyłać pliki między komputerem a telefonem"), Keys.None, (_, _) => { try { Process.Start(new ProcessStartInfo(LanProtocol.HelpUrl(Updater.Repo)) { UseShellExecute = true }); } catch { } }));
        mHelp.DropDownItems.Add(Item(L.T("Strona programu"), Keys.None, (_, _) => { try { Process.Start(new ProcessStartInfo("https://jkusa87-art.github.io/") { UseShellExecute = true }); } catch { } }));
        mHelp.DropDownItems.Add(Item(L.T("Przekaż opinię / sugestię…"), Keys.None, (_, _) => { try { Process.Start(new ProcessStartInfo("https://github.com/" + Updater.Repo + "/issues") { UseShellExecute = true }); } catch { } }));
        mHelp.DropDownItems.Add(new ToolStripSeparator());
        mHelp.DropDownItems.Add(Item(L.T("O programie"), Keys.F1, (_, _) => About()));
        menu.Items.AddRange(new ToolStripItem[] { mFile, mCmd, mTools, mHelp });

        // okrągłe przyciski w prawym rogu (od prawej): ustawienia, motyw, język – jak w pozostałych programach Paker
        {
            var px = LogicalToDeviceUnits(24);
            var cur = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Paker\Settings")?.GetValue("Language") as string ?? "auto";
            var assistantBtn = new PakerRoundButton(px + 8) { Margin = new Padding(0, 0, 6, 0), AccessibleName = AssistantWords.For(L.Language).Title };
            assistantBtn.Click += (_, _) => ShowAssistant();
            var langBtn = new PakerRoundButton(px + 8) { Picture = PakerFlags.Circle(L.Language, px * 2, Theme.SubText, Theme.Text), Margin = new Padding(0, 0, 6, 0) };
            var themeBtn = new PakerRoundButton(px + 8) { Margin = new Padding(0, 0, 6, 0) };
            var gearBtn = new PakerRoundButton(px + 8) { Margin = Padding.Empty };
            var tip = new ToolTip();
            tip.SetToolTip(assistantBtn, AssistantWords.For(L.Language).Title);
            tip.SetToolTip(langBtn, L.Language);
            tip.SetToolTip(gearBtn, L.T("Ustawienia"));
            void Refresh()
            {
                var key = Theme.Current == Theme.Mode.Dark ? "dark" : Theme.Current == Theme.Mode.Light ? "light" : "auto";
                assistantBtn.Picture?.Dispose(); assistantBtn.Picture = Ui.Glyph('\uE8BD', px * 2, Theme.Text); assistantBtn.Invalidate();
                themeBtn.Picture = PakerFlags.ThemeIcon(key, px * 2, Theme.Text); themeBtn.Invalidate();
                gearBtn.Picture = PakerFlags.GearIcon(px * 2, Theme.Text); gearBtn.Invalidate();
                tip.SetToolTip(themeBtn, Theme.Current == Theme.Mode.Dark ? L.T("Ciemny") : Theme.Current == Theme.Mode.Light ? L.T("Jasny") : L.T("Jak system"));
            }
            Refresh();
            langBtn.Click += (_, _) =>
            {
                var fm = new ContextMenuStrip { ShowImageMargin = true, ImageScalingSize = new Size(22, 22) };
                var auto = new ToolStripMenuItem(L.T("Automatycznie (język systemu)"), PakerFlags.Circle("auto", 44, Theme.SubText, Theme.Text)) { Checked = cur == "auto" };
                auto.Click += (_, _) => ChangeLanguage("auto");
                fm.Items.Add(auto);
                foreach (var (code, name) in L.Languages)
                {
                    var c = code;
                    var it = new ToolStripMenuItem(name, PakerFlags.Circle(c, 44, Theme.SubText, Theme.Text)) { Checked = cur == c };
                    it.Click += (_, _) => ChangeLanguage(c);
                    fm.Items.Add(it);
                }
                fm.Closed += (_, _) => BeginInvoke(new Action(fm.Dispose));
                fm.Show(langBtn, new Point(0, langBtn.Height));
            };
            themeBtn.Click += (_, _) =>
            {
                Theme.Current = Theme.Current == Theme.Mode.System ? Theme.Mode.Light : Theme.Current == Theme.Mode.Light ? Theme.Mode.Dark : Theme.Mode.System;
                Theme.Switch(this);
                Refresh();
            };
            gearBtn.Click += (_, _) =>
            {
                var gm = new ContextMenuStrip();
                var simple = new ToolStripMenuItem(L.T("Prosty widok (większe przyciski)")) { Checked = Settings.SimpleView, CheckOnClick = true };
                simple.CheckedChanged += (_, _) => { Settings.SimpleView = simple.Checked; ApplySimpleView(simple.Checked); };
                gm.Items.Add(simple);
                var notify = new ToolStripMenuItem(L.T("Powiadamiaj po zakończeniu długich operacji")) { Checked = Settings.NotifyOnDone, CheckOnClick = true };
                notify.CheckedChanged += (_, _) => Settings.NotifyOnDone = notify.Checked;
                gm.Items.Add(notify);
                if (!AppEnv.IsPackaged)
                    gm.Items.Add(Item(L.T("Ustawienia integracji z Windows…"), Keys.None, (_, _) => { using var f = new IntegrationForm(); f.ShowDialog(this); }));
                gm.Closed += (_, _) => BeginInvoke(new Action(gm.Dispose));
                gm.Show(gearBtn, new Point(0, gearBtn.Height));
            };
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty, Padding = new Padding(0, 2, 6, 2) };
            panel.Controls.Add(assistantBtn); panel.Controls.Add(langBtn); panel.Controls.Add(themeBtn); panel.Controls.Add(gearBtn);
            menu.Items.Add(new ToolStripControlHost(panel) { Alignment = ToolStripItemAlignment.Right, Margin = Padding.Empty });
        }

        // ── pasek narzędzi ──
        _iconPx = LogicalToDeviceUnits(28);
        var tools = _tools = new ToolStrip { ImageScalingSize = new Size(_iconPx, _iconPx), GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 4, 6, 4), RenderMode = ToolStripRenderMode.System };
        tools.Items.Add(Tool(L.T("Otwórz"), '', (_, _) => OpenDialog()));
        tools.Items.Add(Tool(L.T("Spakuj"), '', (_, _) => PackFilesDialog()));
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(Reg("tExtract", Tool(L.T("Wypakuj"), '', (_, _) => ExtractDialog(_list!.SelectedItems.Count > 0 && !IsUpSelected()))));
        tools.Items.Add(Reg("tExtractHere", Tool(L.T("Wypakuj tutaj"), '', (_, _) => ExtractNextTo())));
        tools.Items.Add(Reg("tTest", Tool(L.T("Testuj"), '', (_, _) => TestArchive())));
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(Reg("tAdd", Tool(L.T("Dodaj"), '', (_, _) => AddFilesDialog())));
        tools.Items.Add(Reg("tDelete", Tool(L.T("Usuń"), '', (_, _) => DeleteSelected())));
        tools.Items.Add(new ToolStripSeparator());
        tools.Items.Add(Reg("tInfo", Tool(L.T("Informacje"), '', (_, _) => ShowProperties())));
        foreach (ToolStripItem t in tools.Items) if (t is ToolStripButton b) { b.TextImageRelation = TextImageRelation.ImageAboveText; b.Padding = new Padding(6, 0, 6, 0); }

        // ── pasek adresu ──
        var addrPanel = new Panel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(34), Padding = new Padding(6, 4, 6, 4) };
        var up = new Button { Dock = DockStyle.Left, Width = LogicalToDeviceUnits(34), FlatStyle = FlatStyle.Flat, Image = Ui.Glyph('', LogicalToDeviceUnits(16), Ui.Accent) };
        up.FlatAppearance.BorderSize = 0;
        up.Click += (_, _) => GoUp();
        new ToolTip().SetToolTip(up, L.T("Do folderu nadrzędnego (Backspace)"));
        _address = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = SystemColors.Window };
        addrPanel.Controls.Add(_address);
        addrPanel.Controls.Add(up);

        // ── lista ──
        _icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(LogicalToDeviceUnits(16), LogicalToDeviceUnits(16)) };
        _icons.Images.Add("<up>", Ui.Glyph('', 16, Ui.Accent));
        _list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false,
            SmallImageList = _icons, AllowDrop = true, BorderStyle = BorderStyle.None,
        };
        _list.Columns.Add(L.T("Nazwa"), LogicalToDeviceUnits(320));
        _list.Columns.Add(L.T("Rozmiar"), LogicalToDeviceUnits(100), HorizontalAlignment.Right);
        _list.Columns.Add(L.T("Spakowany"), LogicalToDeviceUnits(100), HorizontalAlignment.Right);
        _list.Columns.Add(L.T("Typ"), LogicalToDeviceUnits(150));
        _list.Columns.Add(L.T("Zmodyfikowano"), LogicalToDeviceUnits(140));
        _list.ItemActivate += (_, _) => ActivateSelected();
        _list.ColumnClick += (_, e) => { _sortDesc = e.Column == _sortColumn && !_sortDesc; _sortColumn = e.Column; ShowFolder(_folder); };
        _list.ItemDrag += (_, _) => DragOut();
        _list.SelectedIndexChanged += (_, _) => UpdateActions();
        _list.ContextMenuStrip = BuildContextMenu();

        // ── ekran powitalny ──
        _welcome = new Panel { Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        var logoPx = LogicalToDeviceUnits(80);
        var logo = new PictureBox { Image = Ui.Logo(logoPx), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(logoPx, logoPx) };
        // po najechaniu kursorem pudełko się rozpakowuje (klatki 1→6), po zjechaniu pakuje z powrotem (6→1)
        var lf = Ui.LiftFrames(logoPx);
        if (lf.Length > 0 && lf[0].Length > 1)
        {
            var fr = lf[0]; int pos = 0, dir = 0;
            var hoverTimer = new System.Windows.Forms.Timer { Interval = 110 };
            hoverTimer.Tick += (_, _) =>
            {
                pos += dir;
                if (pos >= fr.Length - 1) { pos = fr.Length - 1; hoverTimer.Stop(); }
                else if (pos <= 0) { pos = 0; hoverTimer.Stop(); }
                logo.Image = fr[pos];
            };
            logo.MouseEnter += (_, _) => { dir = 1; hoverTimer.Start(); };
            logo.MouseLeave += (_, _) => { dir = -1; hoverTimer.Start(); };
            logo.Disposed += (_, _) => hoverTimer.Dispose();
        }
        var nameLbl = new Label { Text = "Paker by Paker", AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 14f), ForeColor = Color.FromArgb(40, 48, 64), Size = new Size(LogicalToDeviceUnits(520), LogicalToDeviceUnits(26)) };
        var tagLbl = new Label { Text = L.T("spakuje wszystko"), AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10f), ForeColor = Ui.Accent, Size = new Size(LogicalToDeviceUnits(520), LogicalToDeviceUnits(18)) };
        var hello = new Label
        {
            Text = L.T("Przeciągnij tutaj archiwum, aby je otworzyć,\nalbo pliki i foldery, aby je spakować."),
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 12f), ForeColor = Color.DimGray,
            Size = new Size(LogicalToDeviceUnits(520), LogicalToDeviceUnits(48))
        };
        var formats = new Label
        {
            Text = L.T("Rozpakowuje: ZIP, RAR (także RAR5 i wieloczęściowe), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, ARJ, ZIPX\nPakuje: ZIP (także z hasłem AES-256), 7z, TAR, TAR.GZ, TAR.BZ2, GZ"),
            AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray,
            Size = new Size(LogicalToDeviceUnits(620), LogicalToDeviceUnits(36))
        };
        var bOpen = new Button { Text = L.T("Otwórz archiwum…"), Size = new Size(LogicalToDeviceUnits(160), LogicalToDeviceUnits(34)) };
        var bPack = new Button { Text = L.T("Spakuj pliki…"), Size = new Size(LogicalToDeviceUnits(160), LogicalToDeviceUnits(34)) };
        var bSend = new Button { Text = L.T("Wyślij na inne urządzenie") };
        var bRecv = new Button { Text = L.T("Odbierz z innego urządzenia") };
        // ikony na przyciskach (Segoe Fluent Icons): otwórz, spakuj, wyślij, odbierz
        int bi = LogicalToDeviceUnits(20);
        foreach (var (b, g) in new[] { (bOpen, '\uE8E5'), (bPack, '\uE7B8'), (bSend, '\uE724'), (bRecv, '\uE896') })
        {
            b.Image = Ui.Glyph(g, bi, Ui.Accent);
            b.ImageAlign = ContentAlignment.MiddleLeft;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.TextImageRelation = TextImageRelation.ImageBeforeText;
            b.Padding = new Padding(LogicalToDeviceUnits(8), 0, LogicalToDeviceUnits(4), 0);
        }
        foreach (var b in new[] { bSend, bRecv })
            b.Size = new Size(Math.Max(LogicalToDeviceUnits(160), TextRenderer.MeasureText(b.Text, b.Font).Width + LogicalToDeviceUnits(64)), LogicalToDeviceUnits(34));
        bOpen.Click += (_, _) => OpenDialog();
        bPack.Click += (_, _) => PackFilesDialog();
        bSend.Click += (_, _) => SendFilesDialog();
        bRecv.Click += (_, _) => ReceiveForm.Run(this, null);
        _welcome.Controls.AddRange(new Control[] { logo, nameLbl, tagLbl, hello, formats, bOpen, bPack, bSend, bRecv });
        _welcome.Resize += (_, _) =>
        {
            int cx = _welcome.Width / 2, top = Math.Max(2, (_welcome.Height - (logo.Height + nameLbl.Height + tagLbl.Height + hello.Height + formats.Height + bOpen.Height + LogicalToDeviceUnits(14))) / 2);
            logo.Location = new Point(cx - logo.Width / 2, top);
            nameLbl.Location = new Point(cx - nameLbl.Width / 2, logo.Bottom + 4);
            tagLbl.Location = new Point(cx - tagLbl.Width / 2, nameLbl.Bottom);
            hello.Location = new Point(cx - hello.Width / 2, tagLbl.Bottom + 4);
            formats.Location = new Point(cx - formats.Width / 2, hello.Bottom + 2);
            // Otwórz, Spakuj, Wyślij, Odbierz – w jednym rzędzie; gdy okno za wąskie, Wyślij/Odbierz idą rząd niżej
            int gap = 8, y = formats.Bottom + 8;
            var row = new[] { bOpen, bPack, bSend, bRecv };
            int total = row.Sum(b => b.Width) + gap * (row.Length - 1);
            if (total <= _welcome.Width - 16)
            {
                int x = cx - total / 2;
                foreach (var b in row) { b.Location = new Point(x, y); x += b.Width + gap; }
            }
            else
            {
                bOpen.Location = new Point(cx - bOpen.Width - gap / 2, y);
                bPack.Location = new Point(cx + gap / 2, y);
                int w2 = bSend.Width + bRecv.Width + gap, x = cx - w2 / 2, y2 = y + bOpen.Height + gap;
                bSend.Location = new Point(x, y2);
                bRecv.Location = new Point(x + bSend.Width + gap, y2);
            }
        };
        _welcome.AllowDrop = true;

        // ── pasek stanu ──
        var statusStrip = new StatusStrip();
        _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _format = new ToolStripStatusLabel { TextAlign = ContentAlignment.MiddleRight };
        statusStrip.Items.AddRange(new ToolStripItem[] { _status, _format });

        _noteStrip = new NoteStrip();
        _noteStrip.ExpandClicked += () => ExpandNote();
        _notePane = new NotePane { Width = LogicalToDeviceUnits(320) };
        _notePane.CollapseClicked += () => { _noteExpanded = false; UpdateNote(); };
        _notePane.SaveClicked += text => SaveComment(text);

        Controls.Add(_list);
        Controls.Add(_welcome);
        Controls.Add(addrPanel);
        Controls.Add(tools);
        Controls.Add(_notePane); // dokowany tuż pod menu: zaczyna się przy pasku narzędzi i sięga do dołu okna
        Controls.Add(menu);
        Controls.Add(statusStrip);
        Controls.Add(_noteStrip);
        _noteStrip.BringToFront();
        PakerAds.Attach(this, "paker"); // baner z innymi programami Paker
        tools.SizeChanged += (_, _) => UpdateNote();
        Resize += (_, _) => UpdateNote();
        SizeChanged += (_, _) => UpdateNote();
        ClientSizeChanged += (_, _) => UpdateNote();
        Layout += (_, _) => LayoutNote();   // po każdym układzie okna (też po przywróceniu z maksymalizacji) przelicz szerokość
        Shown += (_, _) => UpdateNote();
        MainMenuStrip = menu;

        foreach (Control c in new Control[] { this, _list, _welcome })
        {
            c.DragEnter += OnDragEnter;
            c.DragOver += OnDragEnter;
            c.DragDrop += OnDragDrop;
        }
        KeyDown += OnKeyDown;
        SetArchiveVisible(false);
        Theme.Hook(this);

        // powiadomienie (dymek) po długiej operacji wykonanej, gdy okno było w tle
        _tray = new NotifyIcon { Icon = Ui.AppIcon, Text = Ui.AppName, Visible = false };
        _tray.BalloonTipClosed += (_, _) => { if (_tray != null) _tray.Visible = false; };
        _tray.Click += (_, _) => { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); };
        FormClosed += (_, _) => { _tray?.Dispose(); _tray = null; };

        if (Settings.SimpleView) ApplySimpleView(true);

        Shown += (_, _) =>
        {
            FirstRunForm.MaybeShow(this);
            if (!AppEnv.IsPackaged) Updater.CheckInBackground(this);
        };
    }

    /// <summary>Pokazuje dymek po zakończeniu długiej operacji, jeśli okno było w tle.</summary>
    private void NotifyDone(string message)
    {
        if (!Settings.NotifyOnDone || _tray == null) return;
        if (!Ui.LastRunInBackground || Ui.LastRunElapsed.TotalSeconds < 4) return;
        try
        {
            _tray.Visible = true;
            _tray.BalloonTipTitle = Ui.AppName;
            _tray.BalloonTipText = message;
            _tray.ShowBalloonTip(5000);
        }
        catch { }
    }

    private ToolStripMenuItem BuildThemeMenu()
    {
        var m = new ToolStripMenuItem(L.T("Wygląd"));
        // tylko pozycje motywu – w tym menu są też separatory i inne opcje (Prosty widok, Powiadomienia),
        // których nie wolno odznaczać przy zmianie motywu
        var themeItems = new List<ToolStripMenuItem>();
        void Add(string name, Theme.Mode mode)
        {
            var it = new ToolStripMenuItem(name) { Checked = Theme.Current == mode };
            it.Click += (_, _) =>
            {
                Theme.Current = mode;
                foreach (var x in themeItems) x.Checked = x == it;
                Theme.Switch(this);
            };
            themeItems.Add(it);
            m.DropDownItems.Add(it);
        }
        Add(L.T("Jasny"), Theme.Mode.Light);
        Add(L.T("Ciemny"), Theme.Mode.Dark);
        Add(L.T("Jak system"), Theme.Mode.System);

        m.DropDownItems.Add(new ToolStripSeparator());
        var simple = new ToolStripMenuItem(L.T("Prosty widok (większe przyciski)")) { Checked = Settings.SimpleView, CheckOnClick = true };
        simple.CheckedChanged += (_, _) => { Settings.SimpleView = simple.Checked; ApplySimpleView(simple.Checked); };
        m.DropDownItems.Add(simple);

        var notify = new ToolStripMenuItem(L.T("Powiadamiaj po zakończeniu długich operacji")) { Checked = Settings.NotifyOnDone, CheckOnClick = true };
        notify.CheckedChanged += (_, _) => Settings.NotifyOnDone = notify.Checked;
        m.DropDownItems.Add(notify);
        return m;
    }

    // ───────────────────────── budowa UI ─────────────────────────

    private ToolStripMenuItem Item(string text, Keys keys, EventHandler click)
    {
        var i = new ToolStripMenuItem(text, null, click);
        if (keys != Keys.None) { i.ShortcutKeys = keys; i.ShowShortcutKeys = true; }
        return i;
    }

    private ToolStripMenuItem BuildLanguageMenu()
    {
        var current = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Paker\Settings")?.GetValue("Language") as string ?? "auto";
        var title = L.Language == "en" ? "Language" : L.T("Język") + " / Language";
        var m = new ToolStripMenuItem("🌐 " + title);
        void Add(string code, string name)
        {
            var it = new ToolStripMenuItem(name) { Checked = current == code };
            it.Click += (_, _) => ChangeLanguage(code);
            m.DropDownItems.Add(it);
        }
        Add("auto", L.T("Automatycznie (język systemu)"));
        m.DropDownItems.Add(new ToolStripSeparator());
        foreach (var (code, name) in L.Languages) Add(code, name);
        return m;
    }

    private void ChangeLanguage(string code)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Paker\Settings"))
            k.SetValue("Language", code);
        L.Init(code);
        // napisy w menu pod prawym przyciskiem myszy też w nowym języku
        if (!AppEnv.IsPackaged)
            try { if (Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Paker\Capabilities") != null) ShellIntegration.Apply(IntegrationSettings.Load()); } catch { }
        if (Ui.Confirm(this, L.T("Język zostanie zmieniony po ponownym uruchomieniu Pakera. Uruchomić ponownie teraz?")))
        {
            Application.Restart();
            Environment.Exit(0);
        }
    }

    private ToolStripButton Tool(string text, char glyph, EventHandler click)
    {
        return new ToolStripButton(text, Ui.Glyph(glyph, _iconPx, Ui.Accent), click)
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            Tag = glyph,            // znak ikony – do przerysowania w większym rozmiarze (prosty widok)
            ToolTipText = text,
            AutoToolTip = false,
        };
    }

    /// <summary>Prosty widok: większe ikony i tekst na pasku, mniej przycisków (ukryte zaawansowane).</summary>
    private void ApplySimpleView(bool simple)
    {
        int px = simple ? LogicalToDeviceUnits(40) : _iconPx;
        _tools.SuspendLayout();
        _tools.ImageScalingSize = new Size(px, px);
        _tools.Font = new Font("Segoe UI", simple ? 11f : 9f);
        foreach (ToolStripItem t in _tools.Items)
            if (t is ToolStripButton b && b.Tag is char g)
            {
                var old = b.Image;
                b.Image = Ui.Glyph(g, px, Ui.Accent);
                old?.Dispose();
            }
        // W prostym widoku chowamy rzadziej używane akcje, żeby nie przytłaczać.
        foreach (var k in new[] { "tTest", "tDelete", "tInfo" })
            if (_actions.TryGetValue(k, out var a)) a.Visible = !simple;
        _tools.ResumeLayout();
        UpdateActions();
    }

    private T Reg<T>(string key, T item) where T : ToolStripItem { _actions[key] = item; return item; }

    private ContextMenuStrip BuildContextMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add(Reg("cOpen", new ToolStripMenuItem(L.T("Otwórz"), null, (_, _) => ActivateSelected()) { Font = new Font(Font, FontStyle.Bold) }));
        m.Items.Add(Reg("cPreview", new ToolStripMenuItem(L.T("Podgląd"), null, (_, _) => PreviewSelected())));
        m.Items.Add(Reg("cOpenExt", new ToolStripMenuItem(L.T("Otwórz w domyślnym programie"), null, (_, _) => OpenSelectedExternally())));
        m.Items.Add(Reg("cExtract", new ToolStripMenuItem(L.T("Wypakuj zaznaczone do…"), null, (_, _) => ExtractDialog(true))));
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(Reg("cDelete", new ToolStripMenuItem(L.T("Usuń z archiwum"), null, (_, _) => DeleteSelected())));
        m.Items.Add(Reg("cAdd", new ToolStripMenuItem(L.T("Dodaj pliki tutaj…"), null, (_, _) => AddFilesDialog())));
        m.Opening += (_, e) => { if (_archive == null) e.Cancel = true; UpdateActions(); };
        return m;
    }

    private void SetArchiveVisible(bool visible)
    {
        _welcome.Visible = !visible;
        _list.Visible = visible;
        UpdateActions();
    }

    private bool IsUpSelected() => _list.SelectedItems.Cast<ListViewItem>().Any(i => i.Tag is null);
    private List<ArchiveItem> SelectedItems() => _list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<ArchiveItem>().ToList();

    private void UpdateActions()
    {
        bool open = _archive != null;
        bool sel = SelectedItems().Count > 0;
        bool mod = open && _archive!.CanModify;
        void E(string k, bool v) { if (_actions.TryGetValue(k, out var a)) a.Enabled = v; }
        foreach (var k in new[] { "close", "props", "sendArc", "extract", "extractHere", "test", "tExtract", "tExtractHere", "tTest", "tInfo", "selectAll" }) E(k, open);
        E("extractSel", open && sel); E("cExtract", sel); E("cOpen", sel);
        var oneFile = SelectedItems().FirstOrDefault(i => !i.IsDirectory);
        E("cOpenExt", oneFile != null);
        E("cPreview", oneFile != null && PreviewForm.CanPreview(oneFile.Name));
        E("add", mod); E("tAdd", mod); E("cAdd", mod);
        E("comment", open && ArchiveService.SupportsComment(_archive!.FilePath));
        E("delete", mod && sel); E("tDelete", mod && sel); E("cDelete", mod && sel);
    }

    // ───────────────────────── otwieranie ─────────────────────────

    private void ShowAssistant()
    {
        var revision = _archiveRevision;
        var controller = ArchiveAssistant.Create(() => _archiveRevision, () => _archive != null);
        using var form = new AssistantForm(controller, () => _archive != null);
        if (form.ShowDialog(this) != DialogResult.OK || revision != _archiveRevision) return;
        // The assistant can only route to existing native handlers. ExtractDialog retains
        // destination selection, conflict policy and the existing extraction safety checks.
        switch (form.RequestedAction)
        {
            case "archive.open": OpenDialog(); break;
            case "archive.test" when _archive != null: TestArchive(); break;
            case "archive.extract" when _archive != null: ExtractDialog(false); break;
        }
    }

    private void OpenDialog()
    {
        using var d = new OpenFileDialog
        {
            Title = L.T("Otwórz archiwum"),
            Filter = L.T("Archiwa") + "|" + string.Join(";", ArchiveService.KnownExtensions.Select(e => "*" + e)) + ";*.r00;*.z01;*.part1.rar|" + L.T("Wszystkie pliki") + "|*.*",
        };
        if (d.ShowDialog(this) == DialogResult.OK) OpenArchive(d.FileName);
    }

    public bool OpenArchive(string path, string? folder = null)
    {
        string? pw = _archive?.FilePath == path ? _password : null;
        ArchiveContents? result = null;
        var ok = Ui.Run(this, L.T("Otwieranie archiwum"), Path.GetFileName(path), ref pw,
            (p, pf, prog, ct) => result = ArchiveService.List(path, p), indeterminate: true);
        if (!ok || result == null) return false;

        _archive = result;
        _archiveRevision++;
        LoadComment();
        _password = pw;
        _children = BuildTree(result.Items);
        Text = $"{Path.GetFileName(path)} – {Ui.AppName}";
        _format.Text = $"{result.FormatName}{(result.IsSolid ? ", ciągłe" : "")}{(result.IsEncrypted ? ", szyfrowane 🔒" : "")}";
        SetArchiveVisible(true);
        ShowFolder(folder != null && _children.ContainsKey(folder) ? folder : "");
        return true;
    }

    private static Dictionary<string, List<ArchiveItem>> BuildTree(IReadOnlyList<ArchiveItem> items)
    {
        var d = new Dictionary<string, List<ArchiveItem>>(StringComparer.OrdinalIgnoreCase) { [""] = new() };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in items)
        {
            if (!seen.Add(i.Path)) continue; // duplikaty (np. kilka wersji pliku w TAR)
            var parent = i.Path.Contains('/') ? i.Path[..i.Path.LastIndexOf('/')] : "";
            if (!d.TryGetValue(parent, out var l)) d[parent] = l = new();
            l.Add(i);
            if (i.IsDirectory && !d.ContainsKey(i.Path)) d[i.Path] = new();
        }
        return d;
    }

    private void CloseArchive()
    {
        _archive = null;
        _archiveRevision++;
        _comment = null;
        _noteExpanded = false;
        _notePane.SetSaved("");
        UpdateNote();
        _password = null;
        _children.Clear();
        _list.Items.Clear();
        _address.Text = "";
        _status.Text = "";
        _format.Text = "";
        Text = Ui.AppName;
        SetArchiveVisible(false);
    }

    // ───────────────────────── nawigacja ─────────────────────────

    private void ShowFolder(string folder)
    {
        if (_archive == null) return;
        _folder = folder;
        _address.Text = Path.GetFileName(_archive.FilePath) + (folder.Length > 0 ? "\\" + folder.Replace('/', '\\') : "");
        var items = _children.TryGetValue(folder, out var l) ? l : new List<ArchiveItem>();

        IEnumerable<ArchiveItem> sorted = _sortColumn switch
        {
            1 => items.OrderBy(i => i.Size),
            2 => items.OrderBy(i => i.PackedSize),
            3 => items.OrderBy(i => Ui.TypeName(i.Name, i.IsDirectory), StringComparer.CurrentCultureIgnoreCase),
            4 => items.OrderBy(i => i.Modified ?? DateTime.MinValue),
            5 => items.OrderBy(i => i.Method),
            6 => items.OrderBy(i => i.Crc),
            _ => items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
        };
        if (_sortDesc) sorted = sorted.Reverse();
        sorted = sorted.OrderBy(i => i.IsDirectory ? 0 : 1); // foldery zawsze na górze (sortowanie stabilne)

        _list.BeginUpdate();
        _list.Items.Clear();
        if (folder.Length > 0)
            _list.Items.Add(new ListViewItem("..", "<up>") { Tag = null });
        foreach (var i in sorted)
        {
            var it = new ListViewItem(i.Name, Ui.IconKey(_icons, i.Name, i.IsDirectory)) { Tag = i };
            if (i.IsDirectory)
            {
                var (cnt, size) = FolderStats(i.Path);
                it.SubItems.Add(cnt > 0 ? Ui.Size(size) : "");
                it.SubItems.Add("");
            }
            else
            {
                it.SubItems.Add(Ui.Size(i.Size));
                it.SubItems.Add(i.PackedSize > 0 ? Ui.Size(i.PackedSize) : "");
            }
            it.SubItems.Add(Ui.TypeName(i.Name, i.IsDirectory));
            it.SubItems.Add(i.Modified?.ToString("yyyy-MM-dd HH:mm") ?? "");
            if (i.IsEncrypted) it.ForeColor = Color.FromArgb(160, 70, 0);
            _list.Items.Add(it);
        }
        _list.EndUpdate();

        int files = items.Count(i => !i.IsDirectory), dirs = items.Count(i => i.IsDirectory);
        var total = _archive.Items.Where(i => !i.IsDirectory).ToList();
        _status.Text = L.F("Tutaj: {0} folderów, {1} plików   |   Razem w archiwum: {2} plików, {3}", dirs, files, total.Count, Ui.Size(total.Sum(i => i.Size))) +
                       (_archive.TotalPacked > 0 && _archive.TotalSize > 0 ? $" (spakowane do {Ui.Size(_archive.TotalPacked)}, {100.0 * _archive.TotalPacked / _archive.TotalSize:0}%)" : "");
        UpdateActions();
    }

    private (int count, long size) FolderStats(string path)
    {
        var pre = path + "/";
        int c = 0; long s = 0;
        foreach (var i in _archive!.Items)
            if (!i.IsDirectory && i.Path.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) { c++; s += i.Size; }
        return (c, s);
    }

    private void GoUp()
    {
        if (_archive == null || _folder.Length == 0) return;
        var prev = _folder;
        ShowFolder(_folder.Contains('/') ? _folder[.._folder.LastIndexOf('/')] : "");
        foreach (ListViewItem it in _list.Items)
            if (it.Tag is ArchiveItem a && a.Path.Equals(prev, StringComparison.OrdinalIgnoreCase)) { it.Selected = true; it.Focused = true; it.EnsureVisible(); break; }
    }

    private void ActivateSelected()
    {
        if (_list.SelectedItems.Count == 0) return;
        var first = _list.SelectedItems[0];
        if (first.Tag is null) { GoUp(); return; }
        var item = (ArchiveItem)first.Tag;
        if (item.IsDirectory) { ShowFolder(item.Path); return; }
        OpenFileFromArchive(item);
    }

    /// <summary>
    /// Otwiera plik z archiwum: archiwum → w Pakerze; obraz/tekst (gdy <paramref name="preferPreview"/>) →
    /// szybki podgląd w oknie; pozostałe → domyślny program. Plik jest wypakowywany do folderu tymczasowego.
    /// </summary>
    private void OpenFileFromArchive(ArchiveItem item, bool preferPreview = true)
    {
        // Pliki, które po otwarciu coś uruchamiają, wymagają potwierdzenia – to częsty sposób rozsyłania złośliwego oprogramowania.
        if (IsRunnable(item.Name) &&
            !Ui.Confirm(this, L.F("„{0}” to plik wykonywalny lub skrypt. Jego uruchomienie może zaszkodzić komputerowi.\n\nUruchamiaj tylko pliki z zaufanego źródła. Uruchomić ten plik?", item.Name)))
            return;
        var files = ExtractTemp(new[] { item.Path });
        if (files == null || files.Count == 0) return;
        var f = files[0];
        if (ArchiveService.LooksLikeArchive(f) && Ui.Confirm(this, L.F("„{0}” to archiwum. Otworzyć je w Pakerze?", item.Name)))
        {
            OpenArchive(f);
            return;
        }
        if (preferPreview && PreviewForm.CanPreview(item.Name))
        {
            try { using var p = new PreviewForm(f, item.Name); p.ShowDialog(this); return; }
            catch { /* przy problemie z podglądem otwórz w domyślnym programie */ }
        }
        try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); }
        catch (Exception ex) { Ui.Error(this, L.F("Nie można otworzyć pliku:\n{0}", ex.Message)); }
    }

    private static readonly HashSet<string> RunnableExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta",
        ".lnk", ".msi", ".msp", ".reg", ".cpl", ".jar", ".dll", ".pif", ".appx", ".msix", ".appinstaller", ".url",
    };

    private static bool IsRunnable(string name) => RunnableExts.Contains(Path.GetExtension(name));

    private void OpenSelectedExternally()
    {
        var file = SelectedItems().FirstOrDefault(i => !i.IsDirectory);
        if (file != null) OpenFileFromArchive(file, preferPreview: false);
    }

    private void PreviewSelected()
    {
        var file = SelectedItems().FirstOrDefault(i => !i.IsDirectory);
        if (file != null) OpenFileFromArchive(file, preferPreview: true);
    }

    private List<string>? ExtractTemp(IReadOnlyCollection<string> paths)
    {
        if (_archive == null) return null;
        List<string>? result = null;
        var arc = _archive.FilePath;
        var folder = _folder.Length > 0 ? _folder : null;
        string? pw = _password;
        var ok = Ui.Run(this, L.T("Przygotowywanie plików"), Path.GetFileName(arc), ref pw,
            (p, pf, prog, ct) => result = ArchiveService.ExtractToTemp(arc, p, paths, folder, prog, ct), lift: LiftMode.Shrink);
        _password = pw;
        return ok ? result : null;
    }

    // ───────────────────────── wypakowywanie ─────────────────────────

    private void ExtractDialog(bool selectionOnly)
    {
        if (_archive == null) return;
        var sel = SelectedItems();
        if (selectionOnly && sel.Count == 0) selectionOnly = false;
        var dir = Path.GetDirectoryName(_archive.FilePath)!;
        var suggested = Path.Combine(dir, ArchiveService.ArchiveBaseName(_archive.FilePath));
        using var f = new ExtractForm(suggested, selectionOnly);
        if (f.ShowDialog(this) != DialogResult.OK || f.Destination.Length == 0) return;
        DoExtract(f.Destination, selectionOnly ? sel.Select(s => s.Path).ToList() : null, f.KeepFolders, f.Mode, f.OpenAfter);
    }

    private void ExtractNextTo()
    {
        if (_archive == null) return;
        var arc = _archive.FilePath;
        string? result = null;
        string? pw = _password;
        var ok = Ui.Run(this, L.T("Wypakowywanie"), Path.GetFileName(arc), ref pw, (p, pf, prog, ct) =>
            result = ArchiveService.SmartExtract(arc, new ExtractOptions { Password = p, OnConflict = Ui.ConflictAsker(pf, OverwriteMode.Ask) }, prog, ct), lift: LiftMode.Shrink);
        _password = pw;
        if (ok && result != null) { NotifyDone(L.T("Wypakowano archiwum.")); Ui.OpenInExplorer(result); }
    }

    private void DoExtract(string dest, IReadOnlyCollection<string>? only, bool keepFolders, OverwriteMode mode, bool openAfter)
    {
        var arc = _archive!.FilePath;
        // przy wypakowywaniu zaznaczonych – ścieżki względem bieżącego folderu
        var strip = only != null && _folder.Length > 0 ? _folder : null;
        string? pw = _password;
        int count = 0;
        var ok = Ui.Run(this, L.T("Wypakowywanie"), Path.GetFileName(arc), ref pw, (p, pf, prog, ct) =>
            count = ArchiveService.Extract(arc, dest, new ExtractOptions
            {
                Password = p, OnlyPaths = only, StripPrefix = strip, KeepFolders = keepFolders, OnConflict = Ui.ConflictAsker(pf, mode)
            }, prog, ct), lift: LiftMode.Shrink);
        _password = pw;
        if (!ok) return;
        _status.Text = L.F("Wypakowano {0} plików do: {1}", count, dest);
        NotifyDone(L.F("Wypakowano {0} plików.", count));
        if (openAfter) Ui.OpenInExplorer(dest);
    }

    private void TestArchive()
    {
        if (_archive == null) return;
        var arc = _archive.FilePath;
        (int ok, List<string> errors) res = default;
        string? pw = _password;
        if (!Ui.Run(this, L.T("Testowanie archiwum"), Path.GetFileName(arc), ref pw, (p, pf, prog, ct) =>
            {
                res = ArchiveService.Test(arc, p, prog, ct);
            })) return;
        _password = pw;
        res.errors ??= new();
        if (res.errors.Count == 0)
            Ui.Info(this, L.F("Archiwum jest poprawne.\nSprawdzono plików: {0}. Nie wykryto błędów.", res.ok));
        else
            MessageBox.Show(this, L.F("Wykryto błędy ({0}), poprawnych plików: {1}.\n\n", res.errors.Count, res.ok) + string.Join("\n", res.errors.Take(20)) +
                                  (res.errors.Count > 20 ? L.F("\n… i {0} więcej", res.errors.Count - 20) : ""),
                Ui.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // ───────────────────────── modyfikacja ─────────────────────────

    private void AddFilesDialog()
    {
        if (_archive?.CanModify != true) return;
        using var d = new OpenFileDialog { Title = L.T("Dodaj pliki do archiwum"), Multiselect = true };
        if (d.ShowDialog(this) == DialogResult.OK) AddToArchive(d.FileNames);
    }

    private void AddToArchive(IReadOnlyList<string> files)
    {
        if (_archive?.CanModify != true) return;
        var arc = _archive.FilePath;
        var folder = _folder;
        var where = folder.Length > 0 ? L.F("do folderu „{0}”", folder) : L.T("do archiwum");
        if (!Ui.Confirm(this, L.F("Dodać {0} element(y) {1}?\n\nIstniejące pliki o tych samych nazwach zostaną zastąpione.", files.Count, where))) return;
        string? pw = _password;
        if (Ui.Run(this, L.T("Dodawanie do archiwum"), Path.GetFileName(arc), ref pw, (p, pf, prog, ct) =>
                ArchiveService.Modify(arc, p, Array.Empty<string>(), files, folder, 5, prog, ct), lift: LiftMode.Grow))
        {
            _password = pw;
            NotifyDone(L.T("Dodano pliki do archiwum."));
            OpenArchive(arc, folder);
        }
    }

    private void DeleteSelected()
    {
        if (_archive?.CanModify != true) return;
        var sel = SelectedItems();
        if (sel.Count == 0) return;
        if (!Ui.Confirm(this, sel.Count == 1 ? L.F("Usunąć „{0}” z archiwum?", sel[0].Name) : L.F("Usunąć {0} elementów z archiwum?", sel.Count))) return;
        var arc = _archive.FilePath;
        var folder = _folder;
        var paths = sel.Select(s => s.Path).ToList();
        string? pw = _password;
        if (Ui.Run(this, L.T("Usuwanie z archiwum"), Path.GetFileName(arc), ref pw, (p, pf, prog, ct) =>
                ArchiveService.Modify(arc, p, paths, Array.Empty<string>(), "", 5, prog, ct)))
        {
            _password = pw;
            OpenArchive(arc, folder);
        }
    }

    // ───────────────────────── pakowanie ─────────────────────────

    private void SendFilesDialog()
    {
        using var d = new OpenFileDialog { Title = L.T("Wybierz pliki do wysłania na inne urządzenie"), Multiselect = true };
        if (d.ShowDialog(this) == DialogResult.OK) SendForm.Run(this, d.FileNames);
    }

    private void PackFilesDialog()
    {
        using var d = new OpenFileDialog { Title = L.T("Wybierz pliki do spakowania"), Multiselect = true };
        if (d.ShowDialog(this) == DialogResult.OK) Pack(d.FileNames);
    }

    private void PackFolderDialog()
    {
        using var d = new FolderBrowserDialog { Description = L.T("Wybierz folder do spakowania"), UseDescriptionForTitle = true };
        if (d.ShowDialog(this) == DialogResult.OK) Pack(new[] { d.SelectedPath });
    }

    public void Pack(IReadOnlyList<string> sources)
    {
        var created = CreateArchiveForm.ShowAndCreate(this, sources);
        if (created == null) return;
        NotifyDone(L.F("Utworzono archiwum: {0}", Path.GetFileName(created)));
        if (Ui.Confirm(this, L.F("Utworzono archiwum:\n{0}\n\nOtworzyć je teraz w Pakerze?", created)))
            OpenArchive(created);
    }

    // ───────────────────────── przeciąganie ─────────────────────────

    private bool _draggingOut;

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = !_draggingOut && e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (_draggingOut || e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        BeginInvoke(() => HandleDrop(files)); // nie blokuj Eksploratora w trakcie upuszczania
    }

    private void HandleDrop(string[] files)
    {
        if (files.Length == 1 && File.Exists(files[0]) && ArchiveService.LooksLikeArchive(files[0]) &&
            (_archive == null || !_archive.CanModify || Ui.Confirm(this, L.T("Otworzyć upuszczone archiwum?\n\n(„Nie” – dodaj je jako plik do bieżącego archiwum)"))))
        {
            OpenArchive(files[0]);
            return;
        }
        if (_archive != null && _archive.CanModify) AddToArchive(files);
        else Pack(files);
    }

    private void DragOut()
    {
        var sel = SelectedItems();
        if (sel.Count == 0 || _archive == null) return;
        var arc = _archive.FilePath;
        var strip = _folder.Length > 0 ? _folder.TrimEnd('/') + "/" : "";
        string RelName(string path) => (strip.Length > 0 && path.StartsWith(strip, StringComparison.OrdinalIgnoreCase) ? path[strip.Length..] : path).Replace('/', '\\');

        // Foldery rozwijamy do zawartości, żeby Eksplorator utworzył je razem z plikami.
        var entries = new List<DragEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var it in sel)
        {
            if (!it.IsDirectory)
            {
                if (seen.Add(it.Path)) entries.Add(new DragEntry(it.Path, RelName(it.Path), false, it.Size, it.Modified));
                continue;
            }
            var prefix = it.Path.TrimEnd('/') + "/";
            if (seen.Add(it.Path)) entries.Add(new DragEntry(it.Path, RelName(it.Path), true, 0, it.Modified));
            foreach (var c in _archive.Items)
                if (c.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && seen.Add(c.Path))
                    entries.Add(new DragEntry(c.Path, RelName(c.Path), c.IsDirectory, c.IsDirectory ? 0 : c.Size, c.Modified));
        }
        if (entries.Count == 0) return;

        string? pw = _password;
        var folder = _folder.Length > 0 ? _folder : null;
        // Rozpakowanie dopiero po upuszczeniu (gdy cel zacznie czytać pliki); bez okien, bo działa wewnątrz wywołania COM.
        var title = L.T("Przygotowywanie plików");
        var data = new VirtualFileDrag(entries, files =>
        {
            if (files.Count == 0) return new Dictionary<string, string>();
            // Okno postępu (z Pakerem podnoszącym sztangę) działa we własnym wątku z własną pętlą komunikatów,
            // a rozpakowanie w jego zadaniu – dzięki temu animacja żyje, choć wątek główny czeka w wywołaniu COM.
            Dictionary<string, string>? map = null;
            Exception? error = null;
            var t = new Thread(() =>
            {
                using var pf = new ProgressForm(title, false, LiftMode.Shrink);
                pf.Work = (prog, ct) =>
                {
                    try { map = ArchiveService.ExtractToTempMap(arc, pw, files, folder, prog, ct); }
                    catch (Exception ex) { error = ex; throw; }
                };
                pf.ShowDialog();
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (map == null || error != null) throw new IOException(error?.Message ?? "Anulowano.");
            return map;
        });
        _draggingOut = true;
        try { _list.DoDragDrop(data, DragDropEffects.Copy); }
        finally { _draggingOut = false; }
    }

    // ───────────────────────── inne ─────────────────────────

    private void SelectAll()
    {
        _list.BeginUpdate();
        foreach (ListViewItem i in _list.Items) i.Selected = i.Tag != null;
        _list.EndUpdate();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_archive == null || !_list.Focused) return;
        if (e.KeyCode == Keys.Back) { GoUp(); e.Handled = true; }
        else if (e.KeyCode == Keys.Delete && _archive.CanModify) { DeleteSelected(); e.Handled = true; }
        else if (e.KeyCode == Keys.F5) { OpenArchive(_archive.FilePath, _folder); e.Handled = true; }
    }

    private string? _comment;
    private bool _noteExpanded;
    private readonly NoteStrip _noteStrip;
    private readonly NotePane _notePane;

    /// <summary>Układ karteczki: lewa krawędź = koniec przycisków (liczony z ich szerokości, więc stabilny także w wąskim oknie).</summary>
    private void LayoutNote()
    {
        if (_tools == null) return;
        int left = _tools.Padding.Left + LogicalToDeviceUnits(16);
        foreach (ToolStripItem i in _tools.Items) left += i.Width + i.Margin.Horizontal;
        int top = _tools.Top + LogicalToDeviceUnits(6);
        int w = Math.Max(LogicalToDeviceUnits(160), ClientSize.Width - left); // dokładnie tyle co zwinięta karteczka
        if (_notePane.Width != w) _notePane.Width = w;
        _noteStrip.SetBounds(left, top, Math.Max(0, ClientSize.Width - left - LogicalToDeviceUnits(10)), Math.Max(0, _tools.Height - LogicalToDeviceUnits(12)));
    }

    private void UpdateNote()
    {
        LayoutNote();
        // karteczka jest zawsze widoczna przy otwartym ZIP-ie (także bez opisu – wtedy zachęca: „Dodaj opis…”)
        bool can = _archive != null && ArchiveService.SupportsComment(_archive.FilePath);
        _noteStrip.Note = string.IsNullOrWhiteSpace(_comment) ? "" : _comment!.Trim();
        _notePane.Visible = can && _noteExpanded;
        _noteStrip.Visible = can && !_noteExpanded && _noteStrip.Width >= LogicalToDeviceUnits(120);
    }

    private void ExpandNote()
    {
        _noteExpanded = true;
        UpdateNote();
    }

    /// <summary>Wczytuje opis archiwum (ZIP) i pokazuje go na karteczce.</summary>
    private void LoadComment()
    {
        _comment = _archive == null ? null : ArchiveService.ReadComment(_archive.FilePath);
        _notePane.SetSaved(_comment ?? "");
        UpdateNote();
    }

    /// <summary>Ctrl+D i menu: otwiera karteczkę do edycji.</summary>
    private void EditComment()
    {
        if (_archive == null) return;
        if (!ArchiveService.SupportsComment(_archive.FilePath))
        { Ui.Info(this, L.T("Opis archiwum można dodać tylko do plików ZIP.")); return; }
        ExpandNote();
        _notePane.BeginEdit();
    }

    private void SaveComment(string text)
    {
        if (_archive == null) return;
        try
        {
            ArchiveService.SetComment(_archive.FilePath, text);
            LoadComment();
        }
        catch (Exception ex) { Ui.Error(this, ex.Message); }
    }

    private void ShowProperties()
    {
        if (_archive == null) return;
        var a = _archive;
        var fi = new FileInfo(a.FilePath);
        int files = a.Items.Count(i => !i.IsDirectory), dirs = a.Items.Count(i => i.IsDirectory);
        Ui.Info(this,
            L.F("Plik: {0}\n", a.FilePath) +
            L.F("Rozmiar pliku: {0}\n", Ui.Size(fi.Exists ? fi.Length : 0)) +
            L.F("Format: {0}\n", a.FormatName) +
            L.F("Archiwum ciągłe (solid): {0}\n", (a.IsSolid ? L.T("tak") : L.T("nie"))) +
            L.F("Szyfrowanie: {0}\n", (a.IsEncrypted ? L.T("tak") : L.T("nie"))) +
            L.F("Plików: {0}, folderów: {1}\n", files, dirs) +
            L.F("Rozmiar po rozpakowaniu: {0}\n", Ui.Size(a.TotalSize)) +
            (a.TotalPacked > 0 && a.TotalSize > 0 ? L.F("Stopień kompresji: {0:0.0}%\n", 100.0 * a.TotalPacked / a.TotalSize) : "") +
            L.F("Modyfikacja (dodawanie/usuwanie): {0}", (a.CanModify ? L.T("możliwa") : L.T("niedostępna dla tego formatu"))) +
            (string.IsNullOrWhiteSpace(_comment) ? "" : "\n\n" + L.T("Opis archiwum:") + "\n" + _comment));
    }

    private void About() =>
        Ui.Info(this,
            $"{Ui.AppName} {Application.ProductVersion.Split('+')[0]}\n" +
            L.T("Darmowy archiwizator dla Windows – licencja GPL v3.\n") + $"https://github.com/{Updater.Repo}\n\n" +
            L.T("Rozpakowuje: ZIP, ZIPX, RAR 1.5–5 (również wieloczęściowe i z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, Z, ARJ.\n") +
            L.T("Tworzy: ZIP (opcjonalnie z hasłem AES-256), 7z (LZMA2), TAR, TAR.GZ, TAR.BZ2, GZ.\n\n") +
            L.T("Wykorzystuje bibliotekę SharpCompress (licencja MIT).\n") +
            L.T("Format RAR można tylko rozpakowywać – tworzenie archiwów RAR jest zastrzeżone przez jego autora."));
}
