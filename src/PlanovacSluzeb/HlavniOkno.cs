// Autor: Michael Dluhoš
// Popis: Hlavní grafické okno aplikace (Windows Forms) – jednoduché ovládání tlačítky
//        pro běžného uživatele. Živě zobrazuje rozpisy služeb, přehled lékařů a pravidel,
//        stav jednotlivých vláken i mzdový výkaz hodin pro účtárnu.

using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PlanovacSluzeb;

public class HlavniOkno : Form
{
    private readonly Logger _logger;
    private readonly ParalelniResic _resic;

    private Konfigurace? _konfig;
    private string? _cestaKSouboru;
    private DateTime _posledniZmenaSouboru = DateTime.MinValue;
    private int _naposledyZobrazenoReseni = -1;

    private static readonly JsonSerializerOptions JsonVolby = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // --- Ovládací prvky horního panelu (výběr konfigurace a parametrů) ---
    private readonly ComboBox _cmbScenare = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 195 };
    private readonly Button _btnNovyScenar = new() { Text = "+ Nový", Width = 68, Height = 28 };
    private readonly Button _btnNacist = new() { Text = "Načíst...", Width = 72, Height = 28 };
    private readonly Button _btnUlozit = new() { Text = "Uložit", Width = 64, Height = 28 };
    private readonly Button _btnUlozitJako = new() { Text = "Uložit jako...", Width = 88, Height = 28 };
    private readonly NumericUpDown _numVlakna = new() { Minimum = 1, Maximum = 64, Value = Math.Max(1, Environment.ProcessorCount), Width = 52 };
    private readonly ComboBox _cmbRezim = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
    private readonly NumericUpDown _numLimit = new() { Minimum = 1, Maximum = 1000000, Value = 10, Width = 78 };
    private readonly NumericUpDown _numTimeout = new() { Minimum = 1, Maximum = 86400, Value = 30, Width = 62 };

    // --- Globální pravidla (přepínače přímo v okně pro běžného uživatele) ---
    private readonly CheckBox _chkZakazDenniPoNocni = new() { Text = "Zákaz denní po noční", AutoSize = true, Padding = new Padding(0, 4, 8, 0) };
    private readonly CheckBox _chkZakazDveNocni = new() { Text = "Zákaz 2 nočních po sobě", AutoSize = true, Padding = new Padding(0, 4, 8, 0) };
    private readonly NumericUpDown _numMaxSmenZaDen = new() { Minimum = 1, Maximum = 2, Value = 1, Width = 45 };
    private readonly CheckBox _chkMaxDnuZaSebou = new() { Text = "Max dnů v řadě:", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
    private readonly NumericUpDown _numMaxDnuZaSebou = new() { Minimum = 1, Maximum = 31, Value = 5, Width = 48 };
    private readonly NumericUpDown _numFondHodin = new() { Minimum = 1, Maximum = 168, Value = 40, Width = 52 };
    private bool _nacitamKonfiguraci;

    // --- Ovládací tlačítka výpočtu ---
    private readonly Button _btnStart = new() { Text = "▶ Start", Width = 95, Height = 34, BackColor = Color.FromArgb(220, 245, 220) };
    private readonly Button _btnPauza = new() { Text = "⏸ Pauza", Width = 95, Height = 34 };
    private readonly Button _btnResume = new() { Text = "▶ Resume", Width = 95, Height = 34 };
    private readonly Button _btnRestart = new() { Text = "↻ Restart", Width = 95, Height = 34 };
    private readonly Button _btnStop = new() { Text = "⏹ Stop", Width = 90, Height = 34 };
    private readonly Button _btnVykazCsv = new() { Text = "Export výkazu (CSV)", Width = 150, Height = 34, BackColor = Color.FromArgb(220, 235, 255) };
    private readonly Button _btnOtevritVystup = new() { Text = "Složka výstupů", Width = 115, Height = 34 };
    private readonly Button _btnOtevritLog = new() { Text = "Otevřít log", Width = 95, Height = 34 };
    private readonly Button _btnKonec = new() { Text = "✖ Ukončit", Width = 95, Height = 34, BackColor = Color.FromArgb(255, 225, 225) };

    // --- Informační řádek o stavu ---
    private readonly Label _lblStav = new() { AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
    private readonly Label _lblInfo = new() { AutoSize = true };
    private readonly Label _lblVarovani = new() { AutoSize = true, ForeColor = Color.DarkRed };

    // --- Záložky uprostřed okna ---
    private readonly TabControl _zalozky = new() { Dock = DockStyle.Fill };
    private TabPage _tabVykaz = null!;
    private TabPage _tabOddeleni = null!;
    private readonly NumericUpDown _numCisloRozpisu = new() { Minimum = 1, Maximum = 1, Value = 1, Width = 70 };
    private readonly Label _lblPocetUlozenych = new() { AutoSize = true, Text = "z 0 uložených", Padding = new Padding(0, 6, 12, 0) };
    private readonly Label _lblRozpisInfo = new() { AutoSize = true, Padding = new Padding(0, 6, 0, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
    private readonly Label _lblZadaniSouhrn = new() { AutoSize = true, Padding = new Padding(6, 6, 6, 6) };

    // --- Tlačítka pro správu lékařů ---
    private readonly Button _btnPridatLekare = new() { Text = "+ Přidat lékaře", Width = 120, Height = 28, BackColor = Color.FromArgb(220, 245, 220) };
    private readonly Button _btnUpravitLekare = new() { Text = "✎ Upravit vybraného", Width = 145, Height = 28 };
    private readonly Button _btnSmazatLekare = new() { Text = "✖ Smazat lékaře", Width = 125, Height = 28, BackColor = Color.FromArgb(255, 225, 225) };

    // --- Prvky záložky Nastavení oddělení (období, směny, kvalifikace, výjimky dnů, vztahy) ---
    private readonly TextBox _txtNazevScenare = new() { Width = 240 };
    private readonly NumericUpDown _numPocetDnu = new() { Minimum = 1, Maximum = 365, Value = 7, Width = 60 };
    private readonly ComboBox _cmbPocatecniDen = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 115 };
    private readonly NumericUpDown _numMaxUlozenych = new() { Minimum = 1, Maximum = 100000, Value = 100, Width = 75 };
    private readonly NumericUpDown _numLekaruDenni = new() { Minimum = 1, Maximum = 50, Value = 1, Width = 55 };
    private readonly NumericUpDown _numLekaruNocni = new() { Minimum = 1, Maximum = 50, Value = 1, Width = 55 };
    private readonly CheckBox _chkVikendDenni = new() { Text = "Víkend denní:", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
    private readonly NumericUpDown _numVikendDenni = new() { Minimum = 1, Maximum = 50, Value = 1, Width = 55 };
    private readonly CheckBox _chkVikendNocni = new() { Text = "Víkend noční:", AutoSize = true, Padding = new Padding(8, 4, 0, 0) };
    private readonly NumericUpDown _numVikendNocni = new() { Minimum = 1, Maximum = 50, Value = 1, Width = 55 };

    private readonly ListBox _lstKvalifikace = new() { Width = 360, Height = 95 };
    private readonly Button _btnPridatKvalifikaci = new() { Text = "+ Přidat kvalifikaci", Width = 135, Height = 27 };
    private readonly Button _btnSmazatKvalifikaci = new() { Text = "✖ Smazat", Width = 85, Height = 27 };

    private readonly ListBox _lstPozadavkyDnu = new() { Width = 360, Height = 95 };
    private readonly Button _btnPridatPozadavekDne = new() { Text = "+ Přidat výjimku dne", Width = 145, Height = 27 };
    private readonly Button _btnSmazatPozadavekDne = new() { Text = "✖ Smazat", Width = 85, Height = 27 };

    private readonly ListBox _lstVztahy = new() { Width = 520, Height = 110 };
    private readonly Button _btnZakazSpolecne = new() { Text = "+ Nesmí sloužit spolu", Width = 148, Height = 27 };
    private readonly Button _btnJenVikend = new() { Text = "+ Spolu jen o víkendu", Width = 148, Height = 27 };
    private readonly Button _btnVyzadujeKolegu = new() { Text = "+ Vyžaduje kolegu", Width = 135, Height = 27 };
    private readonly Button _btnSmazatVztah = new() { Text = "✖ Smazat vztah", Width = 115, Height = 27 };
    private readonly List<OdkazVztahu> _odkazyVztahu = new();

    private readonly DataGridView _tabulkaRozpisu = VytvorTabulku();
    private readonly DataGridView _tabulkaLekaru = VytvorTabulku();
    private readonly DataGridView _tabulkaVlaken = VytvorTabulku();
    private readonly DataGridView _tabulkaVykazu = VytvorTabulku();

    // Časovač běží přímo na UI vlákně každých 250 ms -> živě obnovuje obrazovku bez nutnosti řešit Invoke()!
    private readonly System.Windows.Forms.Timer _casovac = new() { Interval = 250 };

    public HlavniOkno(Logger logger, ParalelniResic resic, string? pocatecniSoubor)
    {
        _logger = logger;
        _resic = resic;

        Text = "Plánovač služeb lékařů v nemocnici (Paralelní řešič C#)";
        Size = new Size(1080, 740);
        MinimumSize = new Size(940, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);

        SestavRozvrzeni();
        PripojUdalosti();
        AktualizujZalomeniTextu();
        NaplnSeznamScenaru();

        if (!string.IsNullOrEmpty(pocatecniSoubor))
            NactiSoubor(pocatecniSoubor);
        else if (_cmbScenare.Items.Count > 0)
            _cmbScenare.SelectedIndex = 0; // Načte první scénář pro náhled, ale výpočet NESPUSTÍ!

        AktualizujOvladaciPrvky();
        _casovac.Start();
    }

    private void SestavRozvrzeni()
    {
        // 1) Horní panel: konfigurace a parametry
        var panelKonfig = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8, 8, 8, 4),
            WrapContents = true
        };

        _cmbRezim.Items.AddRange(new object[]
        {
            new PolozkaRezimu(RezimVyhledavani.BEZ_OMEZENI, "BEZ OMEZENÍ"),
            new PolozkaRezimu(RezimVyhledavani.LIMIT, "LIMIT N"),
            new PolozkaRezimu(RezimVyhledavani.TIMEOUT, "TIMEOUT X")
        });
        VyberRezimVCombo(RezimVyhledavani.LIMIT);

        panelKonfig.Controls.Add(VytvorPopisek("Scénář:"));
        panelKonfig.Controls.Add(_cmbScenare);
        panelKonfig.Controls.Add(_btnNovyScenar);
        panelKonfig.Controls.Add(_btnNacist);
        panelKonfig.Controls.Add(_btnUlozit);
        panelKonfig.Controls.Add(_btnUlozitJako);
        panelKonfig.Controls.Add(VytvorPopisek("  Vlákna:"));
        panelKonfig.Controls.Add(_numVlakna);
        panelKonfig.Controls.Add(VytvorPopisek("  Režim:"));
        panelKonfig.Controls.Add(_cmbRezim);
        panelKonfig.Controls.Add(VytvorPopisek("  Limit N:"));
        panelKonfig.Controls.Add(_numLimit);
        panelKonfig.Controls.Add(VytvorPopisek("  Timeout (s):"));
        panelKonfig.Controls.Add(_numTimeout);

        // 2) Panel globálních pravidel (zaškrtávátka a limity, které může uživatel měnit jedním kliknutím)
        var panelPravidla = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8, 2, 8, 4),
            WrapContents = true
        };
        panelPravidla.Controls.Add(VytvorPopisek("Pravidla:"));
        panelPravidla.Controls.Add(_chkZakazDenniPoNocni);
        panelPravidla.Controls.Add(_chkZakazDveNocni);
        panelPravidla.Controls.Add(VytvorPopisek("Max směn/den:"));
        panelPravidla.Controls.Add(_numMaxSmenZaDen);
        panelPravidla.Controls.Add(_chkMaxDnuZaSebou);
        panelPravidla.Controls.Add(_numMaxDnuZaSebou);
        panelPravidla.Controls.Add(VytvorPopisek("  Fond (h/týden):"));
        panelPravidla.Controls.Add(_numFondHodin);

        // 3) Panel tlačítek ovládání výpočtu
        var panelAkce = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(8, 2, 8, 6),
            WrapContents = true
        };
        panelAkce.Controls.AddRange(new Control[]
        {
            _btnStart, _btnPauza, _btnResume, _btnRestart, _btnStop,
            _btnVykazCsv, _btnOtevritVystup, _btnOtevritLog, _btnKonec
        });

        // 4) Informační panel se stavem a případným etickým varováním
        var panelStav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 6),
            BackColor = Color.FromArgb(245, 247, 250)
        };
        panelStav.Controls.Add(_lblStav);
        panelStav.Controls.Add(_lblInfo);
        panelStav.Controls.Add(_lblVarovani);

        // 5) Záložka 1: Rozpisy služeb (přehledná tabulka po dnech se zvýrazněnými víkendy)
        var tabRozpisy = new TabPage("Rozpisy služeb");
        var listaRozpisu = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 4), WrapContents = true };
        listaRozpisu.Controls.Add(VytvorPopisek("Zobrazit rozpis č.:"));
        listaRozpisu.Controls.Add(_numCisloRozpisu);
        listaRozpisu.Controls.Add(_lblPocetUlozenych);
        listaRozpisu.Controls.Add(_lblRozpisInfo);

        _tabulkaRozpisu.Columns.Add("Den", "Den");
        _tabulkaRozpisu.Columns.Add("Denni", "Denní směna (7:00–19:00)");
        _tabulkaRozpisu.Columns.Add("Nocni", "Noční směna (19:00–7:00)");
        _tabulkaRozpisu.Columns[0].FillWeight = 45;
        _tabulkaRozpisu.Columns[1].FillWeight = 100;
        _tabulkaRozpisu.Columns[2].FillWeight = 100;

        tabRozpisy.Controls.Add(_tabulkaRozpisu);
        tabRozpisy.Controls.Add(listaRozpisu);

        // 6) Záložka 2: Přehled a správa lékařů (přidat / upravit / smazat přímo tlačítky)
        var tabLekari = new TabPage("Lékaři");
        var panelZadani = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(6, 4, 6, 4)
        };
        panelZadani.Controls.Add(_lblZadaniSouhrn);

        var panelTlacitkaLekari = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(6, 4, 6, 4),
            WrapContents = true
        };
        panelTlacitkaLekari.Controls.Add(_btnPridatLekare);
        panelTlacitkaLekari.Controls.Add(_btnUpravitLekare);
        panelTlacitkaLekari.Controls.Add(_btnSmazatLekare);
        panelTlacitkaLekari.Controls.Add(VytvorPopisek("  (Tip: dvojklik na řádek otevře úpravu lékaře)"));

        _tabulkaLekaru.Columns.Add("Lekar", "Lékař");
        _tabulkaLekaru.Columns.Add("Kvalifikace", "Kvalifikace");
        _tabulkaLekaru.Columns.Add("Uvazek", "Úvazek");
        _tabulkaLekaru.Columns.Add("Smeny", "Povolená směna");
        _tabulkaLekaru.Columns.Add("Zakazane", "Zakázané dny");
        _tabulkaLekaru.Columns.Add("Limity", "Limity směn");
        _tabulkaLekaru.Columns.Add("Preference", "Preference");
        _tabulkaLekaru.Columns[0].FillWeight = 65;
        _tabulkaLekaru.Columns[2].FillWeight = 45;
        _tabulkaLekaru.Columns[6].FillWeight = 60;

        tabLekari.Controls.Add(_tabulkaLekaru);
        tabLekari.Controls.Add(panelTlacitkaLekari);
        tabLekari.Controls.Add(panelZadani);

        // 7) Záložka 3: Nastavení oddělení (období, počty lékařů na směnách, kvalifikace, výjimky dnů, vztahy)
        _tabOddeleni = SestavZalozkuOddeleni();

        // 8) Záložka 4: Stav jednotlivých vláken
        var tabVlakna = new TabPage("Stav vláken");
        _tabulkaVlaken.Columns.Add("Vlakno", "Vlákno");
        _tabulkaVlaken.Columns.Add("Stav", "Stav");
        _tabulkaVlaken.Columns.Add("Ukoly", "Zpracované úkoly");
        _tabulkaVlaken.Columns.Add("Stavy", "Prohledané stavy");
        _tabulkaVlaken.Columns.Add("Nalezeno", "Nalezené rozpisy");
        tabVlakna.Controls.Add(_tabulkaVlaken);

        // 9) Záložka 5: Mzdový výkaz hodin pro účtárnu (vlastní rozšíření #47)
        _tabVykaz = new TabPage("Výkaz hodin pro účtárnu");
        _tabulkaVykazu.Columns.Add("Lekar", "Lékař");
        _tabulkaVykazu.Columns.Add("Uvazek", "Úvazek");
        _tabulkaVykazu.Columns.Add("Smen", "Směn");
        _tabulkaVykazu.Columns.Add("Celkem", "Celkem h");
        _tabulkaVykazu.Columns.Add("Denni", "Denní h");
        _tabulkaVykazu.Columns.Add("Nocni", "Noční h");
        _tabulkaVykazu.Columns.Add("Vikend", "Víkend h");
        _tabulkaVykazu.Columns.Add("Fond", "Fond h");
        _tabulkaVykazu.Columns.Add("Prescas", "Přesčas h");
        _tabVykaz.Controls.Add(_tabulkaVykazu);

        _zalozky.TabPages.Add(tabRozpisy);
        _zalozky.TabPages.Add(tabLekari);
        _zalozky.TabPages.Add(_tabOddeleni);
        _zalozky.TabPages.Add(tabVlakna);
        _zalozky.TabPages.Add(_tabVykaz);

        // Pořadí přidání je u Dock = Top důležité (přidáváme odspodu nahoru)
        Controls.Add(_zalozky);
        Controls.Add(panelStav);
        Controls.Add(panelAkce);
        Controls.Add(panelPravidla);
        Controls.Add(panelKonfig);
    }

    private void PripojUdalosti()
    {
        _cmbScenare.SelectedIndexChanged += (_, _) =>
        {
            if (_resic.Bezi) return;
            if (_cmbScenare.SelectedItem is PolozkaSouboru p)
                NactiSoubor(p.Cesta);
        };

        _btnNovyScenar.Click += (_, _) => VytvorNovyScenar();
        _btnNacist.Click += (_, _) => VyberSouborDialogem();
        _btnUlozit.Click += (_, _) => UlozAktualniJson();
        _btnUlozitJako.Click += (_, _) => UlozAktualniJsonJako();
        _cmbRezim.SelectedIndexChanged += (_, _) => AktualizujOvladaciPrvky();

        // Při změně libovolného pravidla v okně hned přepočítáme etická/BOZP upozornění a přehled
        _chkZakazDenniPoNocni.CheckedChanged += (_, _) => ZmenaPravidlaVOkne();
        _chkZakazDveNocni.CheckedChanged += (_, _) => ZmenaPravidlaVOkne();
        _numMaxSmenZaDen.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _chkMaxDnuZaSebou.CheckedChanged += (_, _) => ZmenaPravidlaVOkne();
        _numMaxDnuZaSebou.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _numFondHodin.ValueChanged += (_, _) => ZmenaPravidlaVOkne();

        // Nastavení oddělení (období a počty lékařů na směnách)
        _txtNazevScenare.TextChanged += (_, _) => ZmenaPravidlaVOkne();
        _numPocetDnu.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _cmbPocatecniDen.SelectedIndexChanged += (_, _) => ZmenaPravidlaVOkne();
        _numMaxUlozenych.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _numLekaruDenni.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _numLekaruNocni.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _chkVikendDenni.CheckedChanged += (_, _) => ZmenaPravidlaVOkne();
        _numVikendDenni.ValueChanged += (_, _) => ZmenaPravidlaVOkne();
        _chkVikendNocni.CheckedChanged += (_, _) => ZmenaPravidlaVOkne();
        _numVikendNocni.ValueChanged += (_, _) => ZmenaPravidlaVOkne();

        // Správa lékařů tlačítky i dvojklikem
        _btnPridatLekare.Click += (_, _) => PridatLekare();
        _btnUpravitLekare.Click += (_, _) => UpravitVybranehoLekare();
        _btnSmazatLekare.Click += (_, _) => SmazatVybranehoLekare();
        _tabulkaLekaru.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && !_resic.Bezi) UpravitVybranehoLekare(); };

        // Kvalifikace, výjimky dnů a vztahy mezi lékaři
        _btnPridatKvalifikaci.Click += (_, _) => PridatKvalifikaci();
        _btnSmazatKvalifikaci.Click += (_, _) => SmazatKvalifikaci();
        _btnPridatPozadavekDne.Click += (_, _) => PridatPozadavekDne();
        _btnSmazatPozadavekDne.Click += (_, _) => SmazatPozadavekDne();
        _btnZakazSpolecne.Click += (_, _) => PridatVztahDvojice(jenVikend: false);
        _btnJenVikend.Click += (_, _) => PridatVztahDvojice(jenVikend: true);
        _btnVyzadujeKolegu.Click += (_, _) => PridatVztahKolegy();
        _btnSmazatVztah.Click += (_, _) => SmazatVybranyVztah();

        _btnStart.Click += (_, _) => SpustVypocet();
        _btnPauza.Click += (_, _) => { _resic.Pauza(); ObnovObrazovku(); };
        _btnResume.Click += (_, _) => { _resic.Resume(); ObnovObrazovku(); };
        _btnRestart.Click += (_, _) => RestartujVypocet();
        _btnStop.Click += (_, _) => { _resic.Zastav(); ObnovObrazovku(); };
        _btnVykazCsv.Click += (_, _) => ExportujVykazCsv();
        _btnOtevritVystup.Click += (_, _) => OtevriSlozkuVystupu();
        _btnOtevritLog.Click += (_, _) => OtevriSouborVExternimProgramu(_logger.CestaKSouboru);
        _btnKonec.Click += (_, _) => Close();

        _numCisloRozpisu.ValueChanged += (_, _) => ZobrazVybranyRozpisAVykaz();
        _casovac.Tick += (_, _) => ObnovObrazovku();
        Resize += (_, _) => AktualizujZalomeniTextu();

        // Při zavření okna (tlačítkem Konec i křížkem X) čistě zastavíme všechna vlákna
        FormClosing += (_, _) =>
        {
            _casovac.Stop();
            _resic.Zastav();
            _logger.Zapis("SYSTEM", "Aplikace řádně ukončena uživatelem (zavření okna).");
        };
    }

    private void AktualizujZalomeniTextu()
    {
        int maxSirka = Math.Max(400, ClientSize.Width - 40);
        _lblVarovani.MaximumSize = new Size(maxSirka, 0);
        _lblZadaniSouhrn.MaximumSize = new Size(maxSirka - 20, 0);
        _lblRozpisInfo.MaximumSize = new Size(maxSirka - 260, 0);
    }

    private void NaplnSeznamScenaru()
    {
        _cmbScenare.Items.Clear();
        string? slozka = NajdiSlozkuConfig();
        if (slozka == null) return;

        foreach (string soubor in Directory.GetFiles(slozka, "*.json").OrderBy(f => f))
        {
            _cmbScenare.Items.Add(new PolozkaSouboru(Path.GetFileName(soubor), soubor));
        }
    }

    private void VyberSouborDialogem()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Vyber konfigurační soubor nemocnice (JSON)",
            Filter = "JSON konfigurace (*.json)|*.json|Všechny soubory (*.*)|*.*",
            InitialDirectory = NajdiSlozkuConfig() ?? Directory.GetCurrentDirectory()
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            NactiSoubor(dialog.FileName);
    }

    private void NactiSoubor(string cesta)
    {
        try
        {
            string json = File.ReadAllText(cesta, Encoding.UTF8);
            var nova = JsonSerializer.Deserialize<Konfigurace>(json, JsonVolby);
            if (nova == null)
            {
                MessageBox.Show(this, "Soubor JSON je prázdný.", "Chyba načítání", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var chyby = KontrolaPravidel.OverKonfiguraci(nova);
            if (chyby.Count > 0)
            {
                string zprava = "Konfigurace obsahuje chyby:\n- " + string.Join("\n- ", chyby);
                _logger.Zapis("CHYBA", $"Chybná konfigurace v {cesta}: {string.Join("; ", chyby)}");
                MessageBox.Show(this, zprava, "Chyba konfigurace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _konfig = nova;
            _cestaKSouboru = Path.GetFullPath(cesta);
            _posledniZmenaSouboru = File.GetLastWriteTimeUtc(_cestaKSouboru);
            _naposledyZobrazenoReseni = -1;

            NaplnOvladaciPrvkyZKonfigurace(nova);

            // Zobrazíme přehled lékařů, nastavení oddělení a případných etických upozornění
            NaplnPrehledLekaru(nova);
            AktualizujEtickaVarovani();

            _lblRozpisInfo.ForeColor = Color.Black;
            _lblRozpisInfo.Text = $"Načteno: {nova.PocetDnu} dnů, {nova.Lekari.Count} lékařů – klikni na '▶ Start'.";
            _tabulkaRozpisu.Rows.Clear();
            _tabulkaVykazu.Rows.Clear();

            _logger.Zapis("SYSTEM", $"Načtena konfigurace '{nova.NazevScenare}' ze souboru {_cestaKSouboru}");
            ObnovObrazovku();
        }
        catch (Exception ex)
        {
            _logger.Zapis("CHYBA", $"Výjimka při načítání {cesta}: {ex.Message}");
            MessageBox.Show(this, $"Nepodařilo se přečíst soubor JSON:\n{ex.Message}", "Chyba JSON", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void NaplnPrehledLekaru(Konfigurace k)
    {
        // Horní souhrn požadavků oddělení a vztahů mezi lékaři v lidské češtině
        var casti = new List<string>
        {
            $"Období: {k.PocetDnu} dnů | Směny: denní {k.Pozadavky.PocetLekaruDenni}" +
            (k.Pozadavky.PocetLekaruDenniVikend.HasValue ? $" (víkend {k.Pozadavky.PocetLekaruDenniVikend})" : "") +
            $", noční {k.Pozadavky.PocetLekaruNocni}" +
            (k.Pozadavky.PocetLekaruNocniVikend.HasValue ? $" (víkend {k.Pozadavky.PocetLekaruNocniVikend})" : "")
        };

        if (k.Pozadavky.PozadovaneKvalifikace.Count > 0)
        {
            var kv = k.Pozadavky.PozadovaneKvalifikace.Select(p => $"{p.Kvalifikace} (min {p.MinPocet}, {PrelozSmenu(p.Smena)})");
            casti.Add("Požadované kvalifikace: " + string.Join(", ", kv));
        }

        var vztahyText = new List<string>();
        foreach (var d in k.Vztahy.ZakazSpolecne)
            vztahyText.Add($"nesmí spolu: {string.Join(" + ", d)}");
        foreach (var d in k.Vztahy.PouzeSpolecneOVikendu)
            vztahyText.Add($"spolu jen o víkendu: {string.Join(" + ", d)}");
        foreach (var p in k.Vztahy.VyzadujeKolegu)
            vztahyText.Add($"{p.Lekar} jen s ({string.Join(" / ", p.JednohoZ)})");
        if (vztahyText.Count > 0)
            casti.Add("Vztahy: " + string.Join("; ", vztahyText));

        _lblZadaniSouhrn.Text = string.Join("\r\n", casti);

        // Tabulka všech lékařů a jejich individuálních pravidel
        _tabulkaLekaru.Rows.Clear();
        foreach (var l in k.Lekari)
        {
            string kval = l.Kvalifikace.Count > 0 ? string.Join(", ", l.Kvalifikace) : "—";

            string smena = PrelozSmenu(l.PovolenaSmena);
            if (l.OmezeniSmenyPoDnech.Count > 0)
            {
                var obd = l.OmezeniSmenyPoDnech.Select(o => $"dny {o.OdDne}–{o.DoDne}: {PrelozSmenu(o.PovolenaSmena)}");
                smena += $" ({string.Join(", ", obd)})";
            }

            var zakazane = new List<string>();
            if (l.ZakazaneDnyVTydnu.Count > 0) zakazane.Add(string.Join(", ", l.ZakazaneDnyVTydnu));
            if (l.ZakazaneDny.Count > 0) zakazane.Add("dny " + string.Join(", ", l.ZakazaneDny));
            string zakText = zakazane.Count > 0 ? string.Join("; ", zakazane) : "—";

            var limity = new List<string>();
            if (l.MinSmenCelkem.HasValue) limity.Add($"min {l.MinSmenCelkem} celkem");
            if (l.MaxSmenCelkem.HasValue) limity.Add($"max {l.MaxSmenCelkem} celkem");
            if (l.MinSmenZaTyden.HasValue) limity.Add($"min {l.MinSmenZaTyden}/týden");
            if (l.MaxSmenZaTyden.HasValue) limity.Add($"max {l.MaxSmenZaTyden}/týden");
            if (l.MinDennichZaTyden.HasValue) limity.Add($"min {l.MinDennichZaTyden} denní/týden");
            if (l.MinNocnichZaTyden.HasValue) limity.Add($"min {l.MinNocnichZaTyden} noční/týden");
            if (l.MaxDnuZaSebou.HasValue) limity.Add($"max {l.MaxDnuZaSebou} dny v řadě");
            if (l.ZakazDveNocniPoSobe) limity.Add("ne 2 noční po sobě");
            string limText = limity.Count > 0 ? string.Join(", ", limity) : "—";

            string pref = l.PreferovanaSmena.ToUpperInvariant() switch
            {
                "DENNI" => "Denní",
                "NOCNI" => "Noční",
                _ => "—"
            };

            _tabulkaLekaru.Rows.Add(l.Jmeno, kval, $"{l.Uvazek:0.0}", smena, zakText, limText, pref);
        }

        // Obnovíme i seznamy kvalifikací, výjimek dnů a vztahů v záložce Nastavení oddělení
        NaplnSeznamyOddeleni(k);
    }

    private void NaplnOvladaciPrvkyZKonfigurace(Konfigurace nova)
    {
        _nacitamKonfiguraci = true;
        _numVlakna.Value = Math.Clamp(nova.PocetVlaken, (int)_numVlakna.Minimum, (int)_numVlakna.Maximum);
        VyberRezimVCombo(nova.Rezim);
        _numLimit.Value = Math.Clamp(nova.LimitReseni, (int)_numLimit.Minimum, (int)_numLimit.Maximum);
        _numTimeout.Value = Math.Clamp(nova.TimeoutSekundy, (int)_numTimeout.Minimum, (int)_numTimeout.Maximum);

        _chkZakazDenniPoNocni.Checked = nova.Pravidla.ZakazDenniPoNocni;
        _chkZakazDveNocni.Checked = nova.Pravidla.ZakazDveNocniPoSobe;
        _numMaxSmenZaDen.Value = Math.Clamp(nova.Pravidla.MaxSmenZaDen, (int)_numMaxSmenZaDen.Minimum, (int)_numMaxSmenZaDen.Maximum);
        _chkMaxDnuZaSebou.Checked = nova.Pravidla.MaxDnuZaSebou.HasValue;
        if (nova.Pravidla.MaxDnuZaSebou.HasValue)
            _numMaxDnuZaSebou.Value = Math.Clamp(nova.Pravidla.MaxDnuZaSebou.Value, (int)_numMaxDnuZaSebou.Minimum, (int)_numMaxDnuZaSebou.Maximum);
        _numFondHodin.Value = Math.Clamp(nova.FondHodinZaTyden, (int)_numFondHodin.Minimum, (int)_numFondHodin.Maximum);

        _txtNazevScenare.Text = nova.NazevScenare;
        _numPocetDnu.Value = Math.Clamp(nova.PocetDnu, (int)_numPocetDnu.Minimum, (int)_numPocetDnu.Maximum);
        _cmbPocatecniDen.SelectedIndex = Math.Clamp(nova.PocatecniDenVTydnu, 0, 6);
        _numMaxUlozenych.Value = Math.Clamp(nova.MaxUlozenychReseni, (int)_numMaxUlozenych.Minimum, (int)_numMaxUlozenych.Maximum);

        _numLekaruDenni.Value = Math.Clamp(nova.Pozadavky.PocetLekaruDenni, (int)_numLekaruDenni.Minimum, (int)_numLekaruDenni.Maximum);
        _numLekaruNocni.Value = Math.Clamp(nova.Pozadavky.PocetLekaruNocni, (int)_numLekaruNocni.Minimum, (int)_numLekaruNocni.Maximum);
        _chkVikendDenni.Checked = nova.Pozadavky.PocetLekaruDenniVikend.HasValue;
        if (nova.Pozadavky.PocetLekaruDenniVikend.HasValue)
            _numVikendDenni.Value = Math.Clamp(nova.Pozadavky.PocetLekaruDenniVikend.Value, (int)_numVikendDenni.Minimum, (int)_numVikendDenni.Maximum);
        _chkVikendNocni.Checked = nova.Pozadavky.PocetLekaruNocniVikend.HasValue;
        if (nova.Pozadavky.PocetLekaruNocniVikend.HasValue)
            _numVikendNocni.Value = Math.Clamp(nova.Pozadavky.PocetLekaruNocniVikend.Value, (int)_numVikendNocni.Minimum, (int)_numVikendNocni.Maximum);
        _nacitamKonfiguraci = false;
    }

    private void PromitniNastaveniDoKonfigurace()
    {
        if (_konfig == null) return;
        _konfig.PocetVlaken = (int)_numVlakna.Value;
        _konfig.Rezim = ZiskejVybranyRezim();
        _konfig.LimitReseni = (int)_numLimit.Value;
        _konfig.TimeoutSekundy = (int)_numTimeout.Value;

        _konfig.Pravidla.ZakazDenniPoNocni = _chkZakazDenniPoNocni.Checked;
        _konfig.Pravidla.ZakazDveNocniPoSobe = _chkZakazDveNocni.Checked;
        _konfig.Pravidla.MaxSmenZaDen = (int)_numMaxSmenZaDen.Value;
        _konfig.Pravidla.MaxDnuZaSebou = _chkMaxDnuZaSebou.Checked ? (int)_numMaxDnuZaSebou.Value : null;
        _konfig.FondHodinZaTyden = (int)_numFondHodin.Value;

        _konfig.NazevScenare = string.IsNullOrWhiteSpace(_txtNazevScenare.Text) ? "Bez názvu" : _txtNazevScenare.Text.Trim();
        _konfig.PocetDnu = (int)_numPocetDnu.Value;
        _konfig.PocatecniDenVTydnu = Math.Clamp(_cmbPocatecniDen.SelectedIndex, 0, 6);
        _konfig.MaxUlozenychReseni = (int)_numMaxUlozenych.Value;

        _konfig.Pozadavky.PocetLekaruDenni = (int)_numLekaruDenni.Value;
        _konfig.Pozadavky.PocetLekaruNocni = (int)_numLekaruNocni.Value;
        _konfig.Pozadavky.PocetLekaruDenniVikend = _chkVikendDenni.Checked ? (int)_numVikendDenni.Value : null;
        _konfig.Pozadavky.PocetLekaruNocniVikend = _chkVikendNocni.Checked ? (int)_numVikendNocni.Value : null;
    }

    private void ZmenaPravidlaVOkne()
    {
        if (_nacitamKonfiguraci || _konfig == null) return;
        PromitniNastaveniDoKonfigurace();
        NaplnPrehledLekaru(_konfig);
        AktualizujEtickaVarovani();
        AktualizujOvladaciPrvky();
    }

    private void AktualizujEtickaVarovani()
    {
        if (_konfig == null)
        {
            _lblVarovani.Text = "";
            return;
        }
        var varovani = KontrolaPravidel.OverEtickaVarovani(_konfig);
        _lblVarovani.Text = varovani.Count > 0
            ? "Upozornění (etika/BOZP): " + string.Join(" | ", varovani)
            : "";
    }

    private void ZkontrolujZmenuJsonuNaDisku()
    {
        // Pokud uživatel upravil soubor JSON v Poznámkovém bloku a uložil ho, automaticky ho přenačteme!
        if (!string.IsNullOrEmpty(_cestaKSouboru) && File.Exists(_cestaKSouboru))
        {
            DateTime casSouboru = File.GetLastWriteTimeUtc(_cestaKSouboru);
            if (casSouboru != _posledniZmenaSouboru)
                NactiSoubor(_cestaKSouboru);
        }
    }

    private void SpustVypocet()
    {
        if (_konfig == null)
        {
            MessageBox.Show(this, "Nejprve vyber nebo načti konfigurační soubor JSON.", "Chybí konfigurace", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ZkontrolujZmenuJsonuNaDisku();
        PromitniNastaveniDoKonfigurace();

        _naposledyZobrazenoReseni = -1;
        _lblRozpisInfo.ForeColor = Color.Black;
        _lblRozpisInfo.Text = "Výpočet běží...";
        _tabulkaRozpisu.Rows.Clear();
        _tabulkaVykazu.Rows.Clear();

        if (!_resic.Spust(_konfig))
        {
            MessageBox.Show(this, _resic.PosledniChyba ?? "Výpočet se nepodařilo spustit.", "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_resic.ProblemySplnitelnosti.Count > 0)
        {
            _lblRozpisInfo.ForeColor = Color.DarkRed;
            _lblRozpisInfo.Text = "Přípustný rozpis NEEXISTUJE: " + string.Join(" | ", _resic.ProblemySplnitelnosti);
        }

        ObnovObrazovku();
    }

    private void RestartujVypocet()
    {
        if (_konfig == null) return;
        _resic.Zastav();
        SpustVypocet();
    }

    private void ObnovObrazovku()
    {
        AktualizujOvladaciPrvky();

        // 1) Textový souhrn nahoře
        string scenar = _konfig?.NazevScenare ?? "(není načten scénář)";
        _lblStav.Text = $"Scénář: {scenar}   |   Stav: {_resic.PosledniStav}";
        _lblInfo.Text = $"Čas: {_resic.UplynulyCas.TotalSeconds:F2} s   |   " +
                        $"Nalezeno rozpisů: {_resic.CelkemNalezeno:N0}   |   " +
                        $"Fronta úkolů: zbývá {_resic.ZbyvaUkoluVeFronte} z {_resic.CelkemUkolu}";

        // 2) Tabulka stavu jednotlivých vláken
        var stavy = _resic.ZiskejStavyVlaken();
        while (_tabulkaVlaken.Rows.Count < stavy.Length)
            _tabulkaVlaken.Rows.Add();
        while (_tabulkaVlaken.Rows.Count > stavy.Length)
            _tabulkaVlaken.Rows.RemoveAt(_tabulkaVlaken.Rows.Count - 1);

        for (int i = 0; i < stavy.Length; i++)
        {
            var s = stavy[i];
            var r = _tabulkaVlaken.Rows[i];
            r.Cells[0].Value = $"Vlákno {s.IdVlakna}";
            r.Cells[1].Value = s.Stav;
            r.Cells[2].Value = s.ZpracovaneUkoly;
            r.Cells[3].Value = s.ProhledaneStavy;
            r.Cells[4].Value = s.NalezeneRozpisy;
        }

        // 3) Pokud přibyla nová uložená řešení, aktualizujeme výběr rozpisu a tabulku výkazu
        var ulozena = _resic.ZiskejUlozenaReseni();
        if (ulozena.Count != _naposledyZobrazenoReseni)
        {
            _naposledyZobrazenoReseni = ulozena.Count;
            _lblPocetUlozenych.Text = $"z {ulozena.Count} uložených";
            _numCisloRozpisu.Maximum = Math.Max(1, ulozena.Count);

            if (ulozena.Count > 0)
                ZobrazVybranyRozpisAVykaz();
        }

        // 4) Pokud výpočet skončil bez jediného řešení (nebo byl zastaven), nenecháme viset nápis "Výpočet běží..."
        if (!_resic.Bezi && ulozena.Count == 0 && _resic.ProblemySplnitelnosti.Count == 0)
        {
            if (_resic.PosledniStav.StartsWith("Dokončeno"))
            {
                _lblRozpisInfo.ForeColor = Color.DarkRed;
                _lblRozpisInfo.Text = "Výpočet skončil – pro zadaná pravidla neexistuje žádný přípustný rozpis.";
            }
            else if (_resic.PosledniStav.StartsWith("Zastaveno"))
            {
                _lblRozpisInfo.ForeColor = Color.Black;
                _lblRozpisInfo.Text = "Výpočet byl zastaven (zatím 0 nalezených rozpisů).";
            }
        }
    }

    private void ZobrazVybranyRozpisAVykaz()
    {
        if (_konfig == null) return;
        var ulozena = _resic.ZiskejUlozenaReseni();
        if (ulozena.Count == 0) return;

        int index = Math.Clamp((int)_numCisloRozpisu.Value - 1, 0, ulozena.Count - 1);
        var reseni = ulozena[index];
        var pravidla = new KontrolaPravidel(_konfig);

        // Tabulka rozpisu v záložce 1 (se zvýrazněním víkendových dnů)
        _tabulkaRozpisu.Rows.Clear();
        for (int den = 0; den < _konfig.PocetDnu; den++)
        {
            string denPopis = $"Den {den + 1} ({pravidla.NazevDne(den)})";
            string denniText = string.Join(", ", reseni.Smeny[den * 2].Select(i => _konfig.Lekari[i].Jmeno));
            string nocniText = string.Join(", ", reseni.Smeny[den * 2 + 1].Select(i => _konfig.Lekari[i].Jmeno));

            int rowIdx = _tabulkaRozpisu.Rows.Add(denPopis, denniText, nocniText);
            if (pravidla.JeVikend(den))
                _tabulkaRozpisu.Rows[rowIdx].DefaultCellStyle.BackColor = Color.FromArgb(240, 246, 255);
        }

        _lblRozpisInfo.ForeColor = Color.Black;
        _lblRozpisInfo.Text = $"Rozpis #{reseni.CisloReseni} (našlo Vlákno {reseni.CisloVlakna}, splněné preference: {reseni.SplnenePreference})";

        // Mzdový výkaz hodin v záložce 4
        var radky = VykazHodin.SpocitejVykaz(_konfig, pravidla, reseni);
        _tabulkaVykazu.Rows.Clear();

        int sumSmen = 0, sumCelkem = 0, sumDenni = 0, sumNocni = 0, sumVikend = 0, sumFond = 0, sumPrescas = 0;
        foreach (var r in radky)
        {
            _tabulkaVykazu.Rows.Add(
                r.Jmeno, $"{r.Uvazek:0.0}", r.PocetSmen, r.CelkemHodin,
                r.DenniHodin, r.NocniHodin, r.VikendoveHodin, r.FondHodin, r.PrescasHodin);

            sumSmen += r.PocetSmen;
            sumCelkem += r.CelkemHodin;
            sumDenni += r.DenniHodin;
            sumNocni += r.NocniHodin;
            sumVikend += r.VikendoveHodin;
            sumFond += r.FondHodin;
            sumPrescas += r.PrescasHodin;
        }

        // Tučný součtový řádek CELKEM dole v tabulce
        int idxCelkem = _tabulkaVykazu.Rows.Add(
            "CELKEM", "", sumSmen, sumCelkem, sumDenni, sumNocni, sumVikend, sumFond, sumPrescas);
        _tabulkaVykazu.Rows[idxCelkem].DefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
        _tabulkaVykazu.Rows[idxCelkem].DefaultCellStyle.BackColor = Color.FromArgb(235, 240, 248);
    }

    private void ExportujVykazCsv()
    {
        if (_konfig == null) return;
        var ulozena = _resic.ZiskejUlozenaReseni();
        if (ulozena.Count == 0)
        {
            MessageBox.Show(this, "Zatím nebyl nalezen žádný rozpis. Nejdříve klikni na Start.", "Žádný rozpis", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int index = Math.Clamp((int)_numCisloRozpisu.Value - 1, 0, ulozena.Count - 1);
        var reseni = ulozena[index];
        var pravidla = new KontrolaPravidel(_konfig);

        string cestaCsv = VykazHodin.UlozVykazCsv(_konfig, pravidla, reseni);
        _logger.Zapis("VYKAZ", $"Vygenerován mzdový výkaz pro rozpis #{reseni.CisloReseni}: {cestaCsv}");

        _zalozky.SelectedTab = _tabVykaz; // Přepne rovnou na záložku Výkaz hodin pro účtárnu
        var volba = MessageBox.Show(
            this,
            $"Výkaz pro mzdovou účtárnu byl uložen do souboru:\n{cestaCsv}\n\nChcete soubor rovnou otevřít (např. v Excelu)?",
            "Export CSV hotov",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);

        if (volba == DialogResult.Yes)
            OtevriSouborVExternimProgramu(cestaCsv);
    }

    private void VytvorNovyScenar()
    {
        if (_resic.Bezi) return;
        _konfig = new Konfigurace
        {
            NazevScenare = "Nový scénář",
            PocetDnu = 7,
            PocatecniDenVTydnu = 0,
            PocetVlaken = Math.Max(1, Environment.ProcessorCount),
            Rezim = RezimVyhledavani.LIMIT,
            LimitReseni = 10,
            TimeoutSekundy = 30
        };
        _cestaKSouboru = null;
        _posledniZmenaSouboru = DateTime.MinValue;
        _naposledyZobrazenoReseni = -1;

        NaplnOvladaciPrvkyZKonfigurace(_konfig);
        NaplnPrehledLekaru(_konfig);
        AktualizujEtickaVarovani();

        _tabulkaRozpisu.Rows.Clear();
        _tabulkaVykazu.Rows.Clear();
        _lblRozpisInfo.ForeColor = Color.Black;
        _lblRozpisInfo.Text = "Nový scénář – přidej lékaře v záložce 'Lékaři' a nastav směny v 'Nastavení oddělení'.";
        _zalozky.SelectedTab = _tabOddeleni;
        ObnovObrazovku();
    }

    private void UlozAktualniJson()
    {
        if (_konfig == null) return;
        if (string.IsNullOrEmpty(_cestaKSouboru))
        {
            UlozAktualniJsonJako();
            return;
        }
        UlozKonfiguraciDoSouboru(_cestaKSouboru);
    }

    private void UlozAktualniJsonJako()
    {
        if (_konfig == null) return;
        PromitniNastaveniDoKonfigurace();

        string bezpecnyNazev = string.Concat(_konfig.NazevScenare.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        if (string.IsNullOrWhiteSpace(bezpecnyNazev)) bezpecnyNazev = "novy_scenar";

        using var dialog = new SaveFileDialog
        {
            Title = "Uložit konfiguraci scénáře",
            Filter = "Konfigurace (*.json)|*.json",
            FileName = bezpecnyNazev + ".json",
            InitialDirectory = NajdiSlozkuConfig() ?? Directory.GetCurrentDirectory()
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            if (UlozKonfiguraciDoSouboru(dialog.FileName))
            {
                _cestaKSouboru = Path.GetFullPath(dialog.FileName);
                NaplnSeznamScenaru();
            }
        }
    }

    private bool UlozKonfiguraciDoSouboru(string cesta)
    {
        if (_konfig == null) return false;
        PromitniNastaveniDoKonfigurace();

        try
        {
            string json = JsonSerializer.Serialize(_konfig, JsonVolby);
            File.WriteAllText(cesta, json, Encoding.UTF8);
            _posledniZmenaSouboru = File.GetLastWriteTimeUtc(cesta);
            _logger.Zapis("SYSTEM", $"Nastavení uloženo do souboru {cesta}");
            MessageBox.Show(this, $"Nastavení bylo uloženo do:\n{cesta}", "Uloženo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Nepodařilo se uložit soubor:\n{ex.Message}", "Chyba ukládání", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void AktualizujOvladaciPrvky()
    {
        bool bezi = _resic.Bezi;
        bool pauza = _resic.Pozastaveno;
        bool maKonfig = _konfig != null;
        bool lzeEditovat = maKonfig && !bezi;
        var rezim = ZiskejVybranyRezim();

        // Nastavení lze měnit jen když výpočet neběží
        _cmbScenare.Enabled = !bezi;
        _btnNovyScenar.Enabled = !bezi;
        _btnNacist.Enabled = !bezi;
        _btnUlozit.Enabled = lzeEditovat;
        _btnUlozitJako.Enabled = lzeEditovat;
        _numVlakna.Enabled = !bezi;
        _cmbRezim.Enabled = !bezi;
        _numLimit.Enabled = !bezi && rezim == RezimVyhledavani.LIMIT;
        _numTimeout.Enabled = !bezi && rezim == RezimVyhledavani.TIMEOUT;

        _chkZakazDenniPoNocni.Enabled = lzeEditovat;
        _chkZakazDveNocni.Enabled = lzeEditovat;
        _numMaxSmenZaDen.Enabled = lzeEditovat;
        _chkMaxDnuZaSebou.Enabled = lzeEditovat;
        _numMaxDnuZaSebou.Enabled = lzeEditovat && _chkMaxDnuZaSebou.Checked;
        _numFondHodin.Enabled = lzeEditovat;

        // Tlačítka správy lékařů
        _btnPridatLekare.Enabled = lzeEditovat;
        _btnUpravitLekare.Enabled = lzeEditovat && _konfig!.Lekari.Count > 0;
        _btnSmazatLekare.Enabled = lzeEditovat && _konfig!.Lekari.Count > 0;

        // Prvky záložky Nastavení oddělení
        _txtNazevScenare.Enabled = lzeEditovat;
        _numPocetDnu.Enabled = lzeEditovat;
        _cmbPocatecniDen.Enabled = lzeEditovat;
        _numMaxUlozenych.Enabled = lzeEditovat;
        _numLekaruDenni.Enabled = lzeEditovat;
        _numLekaruNocni.Enabled = lzeEditovat;
        _chkVikendDenni.Enabled = lzeEditovat;
        _numVikendDenni.Enabled = lzeEditovat && _chkVikendDenni.Checked;
        _chkVikendNocni.Enabled = lzeEditovat;
        _numVikendNocni.Enabled = lzeEditovat && _chkVikendNocni.Checked;

        _btnPridatKvalifikaci.Enabled = lzeEditovat;
        _btnSmazatKvalifikaci.Enabled = lzeEditovat && _konfig!.Pozadavky.PozadovaneKvalifikace.Count > 0;
        _btnPridatPozadavekDne.Enabled = lzeEditovat;
        _btnSmazatPozadavekDne.Enabled = lzeEditovat && _konfig!.Pozadavky.PozadavkyDnu.Count > 0;

        bool dostLekaruNaVztah = lzeEditovat && _konfig!.Lekari.Count >= 2;
        _btnZakazSpolecne.Enabled = dostLekaruNaVztah;
        _btnJenVikend.Enabled = dostLekaruNaVztah;
        _btnVyzadujeKolegu.Enabled = dostLekaruNaVztah;
        _btnSmazatVztah.Enabled = lzeEditovat && _odkazyVztahu.Count > 0;

        // Stav tlačítek podle aktuální fáze výpočtu
        _btnStart.Enabled = maKonfig && !bezi;
        _btnPauza.Enabled = bezi && !pauza;
        _btnResume.Enabled = bezi && pauza;
        _btnRestart.Enabled = maKonfig;
        _btnStop.Enabled = bezi;
        _btnVykazCsv.Enabled = maKonfig && _resic.ZiskejUlozenaReseni().Count > 0;
    }

    private RezimVyhledavani ZiskejVybranyRezim()
        => _cmbRezim.SelectedItem is PolozkaRezimu p ? p.Hodnota : RezimVyhledavani.LIMIT;

    private void VyberRezimVCombo(RezimVyhledavani rezim)
    {
        for (int i = 0; i < _cmbRezim.Items.Count; i++)
        {
            if (_cmbRezim.Items[i] is PolozkaRezimu p && p.Hodnota == rezim)
            {
                _cmbRezim.SelectedIndex = i;
                return;
            }
        }
    }

    private TabPage SestavZalozkuOddeleni()
    {
        var tab = new TabPage("Nastavení oddělení") { AutoScroll = true, Padding = new Padding(8) };

        _cmbPocatecniDen.Items.AddRange(new object[]
        {
            "Pondělí", "Úterý", "Středa", "Čtvrtek", "Pátek", "Sobota", "Neděle"
        });
        _cmbPocatecniDen.SelectedIndex = 0;

        var hlavni = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(4)
        };

        // 1) Základní údaje a počty lékařů na směnách
        var grpZaklad = new GroupBox { Text = "Období a počty lékařů na směnách", AutoSize = true, Padding = new Padding(10), Margin = new Padding(0, 0, 0, 8) };
        var pnlZaklad = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };

        var radek1 = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        radek1.Controls.Add(VytvorPopisek("Název scénáře:"));
        radek1.Controls.Add(_txtNazevScenare);
        radek1.Controls.Add(VytvorPopisek("  Počet dnů:"));
        radek1.Controls.Add(_numPocetDnu);
        radek1.Controls.Add(VytvorPopisek("  Začíná dnem:"));
        radek1.Controls.Add(_cmbPocatecniDen);
        radek1.Controls.Add(VytvorPopisek("  Max. uložených rozpisů:"));
        radek1.Controls.Add(_numMaxUlozenych);

        var radek2 = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        radek2.Controls.Add(VytvorPopisek("Lékařů na denní směnu:"));
        radek2.Controls.Add(_numLekaruDenni);
        radek2.Controls.Add(VytvorPopisek("  Lékařů na noční směnu:"));
        radek2.Controls.Add(_numLekaruNocni);
        radek2.Controls.Add(_chkVikendDenni);
        radek2.Controls.Add(_numVikendDenni);
        radek2.Controls.Add(_chkVikendNocni);
        radek2.Controls.Add(_numVikendNocni);

        pnlZaklad.Controls.Add(radek1);
        pnlZaklad.Controls.Add(radek2);
        grpZaklad.Controls.Add(pnlZaklad);

        // 2) Kvalifikace a výjimky dnů vedle sebe
        var radekSeznamy = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 8) };

        var grpKval = new GroupBox { Text = "Požadované kvalifikace na směnách", AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 0, 12, 0) };
        var pnlKval = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        var tlacitkaKval = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        tlacitkaKval.Controls.Add(_btnPridatKvalifikaci);
        tlacitkaKval.Controls.Add(_btnSmazatKvalifikaci);
        pnlKval.Controls.Add(tlacitkaKval);
        pnlKval.Controls.Add(_lstKvalifikace);
        grpKval.Controls.Add(pnlKval);

        var grpDny = new GroupBox { Text = "Výjimky počtu lékařů pro konkrétní dny", AutoSize = true, Padding = new Padding(8) };
        var pnlDny = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        var tlacitkaDny = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        tlacitkaDny.Controls.Add(_btnPridatPozadavekDne);
        tlacitkaDny.Controls.Add(_btnSmazatPozadavekDne);
        pnlDny.Controls.Add(tlacitkaDny);
        pnlDny.Controls.Add(_lstPozadavkyDnu);
        grpDny.Controls.Add(pnlDny);

        radekSeznamy.Controls.Add(grpKval);
        radekSeznamy.Controls.Add(grpDny);

        // 3) Vztahy mezi lékaři
        var grpVztahy = new GroupBox { Text = "Vztahy mezi lékaři (společné služby)", AutoSize = true, Padding = new Padding(8) };
        var pnlVztahy = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        var tlacitkaVztahy = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        tlacitkaVztahy.Controls.Add(_btnZakazSpolecne);
        tlacitkaVztahy.Controls.Add(_btnJenVikend);
        tlacitkaVztahy.Controls.Add(_btnVyzadujeKolegu);
        tlacitkaVztahy.Controls.Add(_btnSmazatVztah);
        pnlVztahy.Controls.Add(tlacitkaVztahy);
        pnlVztahy.Controls.Add(_lstVztahy);
        grpVztahy.Controls.Add(pnlVztahy);

        hlavni.Controls.Add(grpZaklad);
        hlavni.Controls.Add(radekSeznamy);
        hlavni.Controls.Add(grpVztahy);
        tab.Controls.Add(hlavni);
        return tab;
    }

    private void NaplnSeznamyOddeleni(Konfigurace k)
    {
        _lstKvalifikace.Items.Clear();
        foreach (var p in k.Pozadavky.PozadovaneKvalifikace)
            _lstKvalifikace.Items.Add($"{p.Kvalifikace}: min. {p.MinPocet} ({PrelozSmenu(p.Smena)})");

        _lstPozadavkyDnu.Items.Clear();
        foreach (var p in k.Pozadavky.PozadavkyDnu)
        {
            var casti = new List<string>();
            if (p.PocetLekaruDenni.HasValue) casti.Add($"denní {p.PocetLekaruDenni}");
            if (p.PocetLekaruNocni.HasValue) casti.Add($"noční {p.PocetLekaruNocni}");
            _lstPozadavkyDnu.Items.Add($"Den {p.Den}: {string.Join(", ", casti)}");
        }

        _lstVztahy.Items.Clear();
        _odkazyVztahu.Clear();
        for (int i = 0; i < k.Vztahy.ZakazSpolecne.Count; i++)
        {
            _odkazyVztahu.Add(new OdkazVztahu(TypVztahu.ZakazSpolecne, i));
            _lstVztahy.Items.Add($"Nesmí sloužit spolu: {string.Join(" + ", k.Vztahy.ZakazSpolecne[i])}");
        }
        for (int i = 0; i < k.Vztahy.PouzeSpolecneOVikendu.Count; i++)
        {
            _odkazyVztahu.Add(new OdkazVztahu(TypVztahu.PouzeVikend, i));
            _lstVztahy.Items.Add($"Spolu jen o víkendu: {string.Join(" + ", k.Vztahy.PouzeSpolecneOVikendu[i])}");
        }
        for (int i = 0; i < k.Vztahy.VyzadujeKolegu.Count; i++)
        {
            var p = k.Vztahy.VyzadujeKolegu[i];
            _odkazyVztahu.Add(new OdkazVztahu(TypVztahu.VyzadujeKolegu, i));
            _lstVztahy.Items.Add($"{p.Lekar} smí sloužit jen s: {string.Join(" / ", p.JednohoZ)}");
        }
    }

    private void PridatLekare()
    {
        if (_konfig == null || _resic.Bezi) return;
        using var dialog = new DialogLekar(null, _konfig.PocetDnu);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (_konfig.Lekari.Any(l => l.Jmeno.Equals(dialog.Vysledek.Jmeno, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, $"Lékař se jménem '{dialog.Vysledek.Jmeno}' už v seznamu existuje.", "Duplicitní jméno", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _konfig.Lekari.Add(dialog.Vysledek);
        ZmenaPravidlaVOkne();
    }

    private void UpravitVybranehoLekare()
    {
        if (_konfig == null || _resic.Bezi) return;
        if (_tabulkaLekaru.SelectedRows.Count == 0)
        {
            MessageBox.Show(this, "Nejprve klikni na řádek lékaře, kterého chceš upravit.", "Není vybrán lékař", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int idx = _tabulkaLekaru.SelectedRows[0].Index;
        if (idx < 0 || idx >= _konfig.Lekari.Count) return;

        string stareJmeno = _konfig.Lekari[idx].Jmeno;
        using var dialog = new DialogLekar(_konfig.Lekari[idx], _konfig.PocetDnu);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        bool duplicitni = _konfig.Lekari
            .Where((_, i) => i != idx)
            .Any(l => l.Jmeno.Equals(dialog.Vysledek.Jmeno, StringComparison.OrdinalIgnoreCase));
        if (duplicitni)
        {
            MessageBox.Show(this, $"Lékař se jménem '{dialog.Vysledek.Jmeno}' už v seznamu existuje.", "Duplicitní jméno", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _konfig.Lekari[idx] = dialog.Vysledek;
        if (!stareJmeno.Equals(dialog.Vysledek.Jmeno, StringComparison.OrdinalIgnoreCase))
            PrejmenujLekareVeVztazich(_konfig.Vztahy, stareJmeno, dialog.Vysledek.Jmeno);

        ZmenaPravidlaVOkne();
    }

    private void SmazatVybranehoLekare()
    {
        if (_konfig == null || _resic.Bezi) return;
        if (_tabulkaLekaru.SelectedRows.Count == 0)
        {
            MessageBox.Show(this, "Nejprve klikni na řádek lékaře, kterého chceš smazat.", "Není vybrán lékař", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int idx = _tabulkaLekaru.SelectedRows[0].Index;
        if (idx < 0 || idx >= _konfig.Lekari.Count) return;

        string jmeno = _konfig.Lekari[idx].Jmeno;
        var potvrzeni = MessageBox.Show(this, $"Opravdu chceš odstranit lékaře '{jmeno}'?", "Smazat lékaře", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (potvrzeni != DialogResult.Yes) return;

        _konfig.Lekari.RemoveAt(idx);
        OdstranLekareZeVztahu(_konfig.Vztahy, jmeno);
        ZmenaPravidlaVOkne();
    }

    private void PridatKvalifikaci()
    {
        if (_konfig == null || _resic.Bezi) return;
        var zname = _konfig.Lekari.SelectMany(l => l.Kvalifikace);
        using var dialog = new DialogKvalifikace(zname);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _konfig.Pozadavky.PozadovaneKvalifikace.Add(dialog.Vysledek);
        ZmenaPravidlaVOkne();
    }

    private void SmazatKvalifikaci()
    {
        if (_konfig == null || _resic.Bezi) return;
        int idx = _lstKvalifikace.SelectedIndex;
        if (idx < 0 || idx >= _konfig.Pozadavky.PozadovaneKvalifikace.Count) return;

        _konfig.Pozadavky.PozadovaneKvalifikace.RemoveAt(idx);
        ZmenaPravidlaVOkne();
    }

    private void PridatPozadavekDne()
    {
        if (_konfig == null || _resic.Bezi) return;
        using var dialog = new DialogPozadavekDne(_konfig.PocetDnu, _konfig.Pozadavky.PocetLekaruDenni, _konfig.Pozadavky.PocetLekaruNocni);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _konfig.Pozadavky.PozadavkyDnu.RemoveAll(p => p.Den == dialog.Vysledek.Den);
        _konfig.Pozadavky.PozadavkyDnu.Add(dialog.Vysledek);
        _konfig.Pozadavky.PozadavkyDnu.Sort((a, b) => a.Den.CompareTo(b.Den));
        ZmenaPravidlaVOkne();
    }

    private void SmazatPozadavekDne()
    {
        if (_konfig == null || _resic.Bezi) return;
        int idx = _lstPozadavkyDnu.SelectedIndex;
        if (idx < 0 || idx >= _konfig.Pozadavky.PozadavkyDnu.Count) return;

        _konfig.Pozadavky.PozadavkyDnu.RemoveAt(idx);
        ZmenaPravidlaVOkne();
    }

    private void PridatVztahDvojice(bool jenVikend)
    {
        if (_konfig == null || _resic.Bezi || _konfig.Lekari.Count < 2) return;
        var jmena = _konfig.Lekari.Select(l => l.Jmeno).ToList();
        string titulek = jenVikend ? "Spolu jen o víkendu" : "Nesmí sloužit společně";
        using var dialog = new DialogDvojiceLekaru(titulek, jmena);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var dvojice = new List<string> { dialog.Lekar1, dialog.Lekar2 };
        if (jenVikend)
            _konfig.Vztahy.PouzeSpolecneOVikendu.Add(dvojice);
        else
            _konfig.Vztahy.ZakazSpolecne.Add(dvojice);

        ZmenaPravidlaVOkne();
    }

    private void PridatVztahKolegy()
    {
        if (_konfig == null || _resic.Bezi || _konfig.Lekari.Count < 2) return;
        var jmena = _konfig.Lekari.Select(l => l.Jmeno).ToList();
        using var dialog = new DialogVyzadujeKolegu(jmena);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _konfig.Vztahy.VyzadujeKolegu.Add(dialog.Vysledek);
        ZmenaPravidlaVOkne();
    }

    private void SmazatVybranyVztah()
    {
        if (_konfig == null || _resic.Bezi) return;
        int idx = _lstVztahy.SelectedIndex;
        if (idx < 0 || idx >= _odkazyVztahu.Count) return;

        var odkaz = _odkazyVztahu[idx];
        switch (odkaz.Typ)
        {
            case TypVztahu.ZakazSpolecne:
                _konfig.Vztahy.ZakazSpolecne.RemoveAt(odkaz.Index);
                break;
            case TypVztahu.PouzeVikend:
                _konfig.Vztahy.PouzeSpolecneOVikendu.RemoveAt(odkaz.Index);
                break;
            case TypVztahu.VyzadujeKolegu:
                _konfig.Vztahy.VyzadujeKolegu.RemoveAt(odkaz.Index);
                break;
        }
        ZmenaPravidlaVOkne();
    }

    private static void PrejmenujLekareVeVztazich(VztahyLekaru vztahy, string stareJmeno, string noveJmeno)
    {
        foreach (var d in vztahy.ZakazSpolecne)
            for (int i = 0; i < d.Count; i++)
                if (d[i].Equals(stareJmeno, StringComparison.OrdinalIgnoreCase)) d[i] = noveJmeno;

        foreach (var d in vztahy.PouzeSpolecneOVikendu)
            for (int i = 0; i < d.Count; i++)
                if (d[i].Equals(stareJmeno, StringComparison.OrdinalIgnoreCase)) d[i] = noveJmeno;

        foreach (var p in vztahy.VyzadujeKolegu)
        {
            if (p.Lekar.Equals(stareJmeno, StringComparison.OrdinalIgnoreCase)) p.Lekar = noveJmeno;
            for (int i = 0; i < p.JednohoZ.Count; i++)
                if (p.JednohoZ[i].Equals(stareJmeno, StringComparison.OrdinalIgnoreCase)) p.JednohoZ[i] = noveJmeno;
        }
    }

    private static void OdstranLekareZeVztahu(VztahyLekaru vztahy, string jmeno)
    {
        vztahy.ZakazSpolecne.RemoveAll(d => d.Any(x => x.Equals(jmeno, StringComparison.OrdinalIgnoreCase)));
        vztahy.PouzeSpolecneOVikendu.RemoveAll(d => d.Any(x => x.Equals(jmeno, StringComparison.OrdinalIgnoreCase)));
        vztahy.VyzadujeKolegu.RemoveAll(p => p.Lekar.Equals(jmeno, StringComparison.OrdinalIgnoreCase));
        foreach (var p in vztahy.VyzadujeKolegu)
            p.JednohoZ.RemoveAll(x => x.Equals(jmeno, StringComparison.OrdinalIgnoreCase));
        vztahy.VyzadujeKolegu.RemoveAll(p => p.JednohoZ.Count == 0);
    }

    private void OtevriSlozkuVystupu()
    {
        string slozka = Path.Combine(AppContext.BaseDirectory, "vystup");
        Directory.CreateDirectory(slozka);
        OtevriSouborVExternimProgramu(slozka);
    }

    private void OtevriSouborVExternimProgramu(string cesta)
    {
        try
        {
            Process.Start(new ProcessStartInfo(cesta) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Nepodařilo se otevřít:\n{cesta}\n{ex.Message}", "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string? NajdiSlozkuConfig()
    {
        string vAktualni = Path.Combine(Directory.GetCurrentDirectory(), "config");
        if (Directory.Exists(vAktualni)) return vAktualni;

        var slozka = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && slozka != null; i++)
        {
            string kandidat = Path.Combine(slozka.FullName, "config");
            if (Directory.Exists(kandidat)) return kandidat;
            slozka = slozka.Parent;
        }
        return null;
    }

    private static string PrelozSmenu(string smena) => smena.ToUpperInvariant() switch
    {
        "DENNI" => "Jen denní",
        "NOCNI" => "Jen noční",
        _ => "Obě"
    };

    private static Label VytvorPopisek(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Padding = new Padding(0, 6, 0, 0)
    };

    private static DataGridView VytvorTabulku() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        BackgroundColor = Color.White
    };

    private sealed class PolozkaSouboru
    {
        public string Nazev { get; }
        public string Cesta { get; }
        public PolozkaSouboru(string nazev, string cesta) { Nazev = nazev; Cesta = cesta; }
        public override string ToString() => Nazev;
    }

    private sealed class PolozkaRezimu
    {
        public RezimVyhledavani Hodnota { get; }
        public string Popis { get; }
        public PolozkaRezimu(RezimVyhledavani hodnota, string popis) { Hodnota = hodnota; Popis = popis; }
        public override string ToString() => Popis;
    }

    private enum TypVztahu { ZakazSpolecne, PouzeVikend, VyzadujeKolegu }

    private sealed class OdkazVztahu
    {
        public TypVztahu Typ { get; }
        public int Index { get; }
        public OdkazVztahu(TypVztahu typ, int index) { Typ = typ; Index = index; }
    }
}
