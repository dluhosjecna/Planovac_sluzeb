// Autor: Michael Dluhoš
// Popis: Jednoduché dialogy pro úpravu lékařů, požadavků na směny a vztahů mezi lékaři
//        bez nutnosti upravovat soubor JSON ručně.

namespace PlanovacSluzeb;

/// <summary>
/// Dialog pro přidání nebo úpravu jednoho lékaře a všech jeho pravidel.
/// </summary>
public class DialogLekar : Form
{
    public Lekar Vysledek { get; private set; }

    private readonly int _pocetDnu;
    private readonly List<OmezeniSmenyObdobi> _obdobi;

    private readonly TextBox _txtJmeno = new() { Width = 260 };
    private readonly TextBox _txtKvalifikace = new() { Width = 260 };
    private readonly NumericUpDown _numUvazek = new() { Minimum = 0.1m, Maximum = 2.0m, DecimalPlaces = 1, Increment = 0.1m, Value = 1.0m, Width = 75 };
    private readonly ComboBox _cmbPovolenaSmena = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly ComboBox _cmbPreference = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };

    private static readonly string[] DnyKody = { "Po", "Ut", "St", "Ct", "Pa", "So", "Ne" };
    private static readonly string[] DnyPopisky = { "Po", "Út", "St", "Čt", "Pá", "So", "Ne" };
    private readonly CheckBox[] _chkDny = new CheckBox[7];
    private readonly TextBox _txtZakazaneDny = new() { Width = 260 };

    private readonly CheckBox _chkMinCelkem = new() { Text = "Min. směn celkem:", AutoSize = true };
    private readonly NumericUpDown _numMinCelkem = new() { Minimum = 0, Maximum = 500, Width = 65 };
    private readonly CheckBox _chkMaxCelkem = new() { Text = "Max. směn celkem:", AutoSize = true };
    private readonly NumericUpDown _numMaxCelkem = new() { Minimum = 0, Maximum = 500, Width = 65 };

    private readonly CheckBox _chkMinTyden = new() { Text = "Min. směn / týden:", AutoSize = true };
    private readonly NumericUpDown _numMinTyden = new() { Minimum = 0, Maximum = 14, Width = 65 };
    private readonly CheckBox _chkMaxTyden = new() { Text = "Max. směn / týden:", AutoSize = true };
    private readonly NumericUpDown _numMaxTyden = new() { Minimum = 0, Maximum = 14, Width = 65 };

    private readonly CheckBox _chkMinDenniTyden = new() { Text = "Min. denních / týden:", AutoSize = true };
    private readonly NumericUpDown _numMinDenniTyden = new() { Minimum = 0, Maximum = 7, Width = 65 };
    private readonly CheckBox _chkMinNocniTyden = new() { Text = "Min. nočních / týden:", AutoSize = true };
    private readonly NumericUpDown _numMinNocniTyden = new() { Minimum = 0, Maximum = 7, Width = 65 };

    private readonly CheckBox _chkMaxDnuZaSebou = new() { Text = "Max. dnů v řadě:", AutoSize = true };
    private readonly NumericUpDown _numMaxDnuZaSebou = new() { Minimum = 1, Maximum = 31, Value = 5, Width = 65 };

    private readonly CheckBox _chkZakazDveNocni = new() { Text = "Zákaz 2 nočních směn po sobě", AutoSize = true };
    private readonly ComboBox _cmbZakazDenniPoNocni = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };

    private readonly ListBox _lstObdobi = new() { Width = 360, Height = 70 };
    private readonly NumericUpDown _numOdDne = new() { Minimum = 1, Maximum = 365, Value = 1, Width = 55 };
    private readonly NumericUpDown _numDoDne = new() { Minimum = 1, Maximum = 365, Value = 7, Width = 55 };
    private readonly ComboBox _cmbObdobiSmena = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };

    public DialogLekar(Lekar? existujici, int pocetDnu)
    {
        _pocetDnu = Math.Max(1, pocetDnu);
        Vysledek = existujici ?? new Lekar();
        _obdobi = Vysledek.OmezeniSmenyPoDnech
            .Select(o => new OmezeniSmenyObdobi { OdDne = o.OdDne, DoDne = o.DoDne, PovolenaSmena = o.PovolenaSmena })
            .ToList();

        Text = existujici == null ? "Přidat nového lékaře" : $"Upravit lékaře – {existujici.Jmeno}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9f);
        Padding = new Padding(12);

        SestavFormular();
        NaplnHodnoty(Vysledek);
    }

    private void SestavFormular()
    {
        _cmbPovolenaSmena.Items.AddRange(new object[] { "Obě (denní i noční)", "Jen denní", "Jen noční" });
        _cmbPreference.Items.AddRange(new object[] { "Žádná preference", "Preferuje denní", "Preferuje noční" });
        _cmbZakazDenniPoNocni.Items.AddRange(new object[] { "Podle globálního pravidla", "Ano – zakázat", "Ne – povolit" });
        _cmbObdobiSmena.Items.AddRange(new object[] { "Jen denní", "Jen noční", "Obě" });
        _cmbObdobiSmena.SelectedIndex = 0;

        _numOdDne.Maximum = _pocetDnu;
        _numDoDne.Maximum = _pocetDnu;
        _numDoDne.Value = Math.Min(7, _pocetDnu);

        var hlavni = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
            Padding = new Padding(4)
        };
        hlavni.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hlavni.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        int radek = 0;
        PridatRadek(hlavni, ref radek, "Jméno lékaře:", _txtJmeno);
        PridatRadek(hlavni, ref radek, "Kvalifikace (oddělit čárkou):", _txtKvalifikace);
        PridatRadek(hlavni, ref radek, "Úvazek (1,0 = plný):", _numUvazek);
        PridatRadek(hlavni, ref radek, "Povolená směna:", _cmbPovolenaSmena);
        PridatRadek(hlavni, ref radek, "Preference (nezávazná):", _cmbPreference);

        // Zakázané dny v týdnu jako 7 zaškrtávátek
        var panelDny = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 3, 0, 3) };
        for (int i = 0; i < 7; i++)
        {
            _chkDny[i] = new CheckBox { Text = DnyPopisky[i], AutoSize = true, Margin = new Padding(0, 2, 8, 0) };
            panelDny.Controls.Add(_chkDny[i]);
        }
        PridatRadek(hlavni, ref radek, "Nemůže v tyto dny týdne:", panelDny);

        var panelZakDny = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0, 3, 0, 3) };
        panelZakDny.Controls.Add(_txtZakazaneDny);
        panelZakDny.Controls.Add(new Label
        {
            Text = $"Konkrétní čísla dnů 1–{_pocetDnu} (např. 5, 6 nebo 8-14 pro dovolenou)",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Font = new Font("Segoe UI", 8f)
        });
        PridatRadek(hlavni, ref radek, "Dovolená / zakázané dny:", panelZakDny);

        // Limity směn v přehledném boxu
        var grpLimity = new GroupBox { Text = "Limity směn (zaškrtni jen to, co platí)", AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 6, 0, 6) };
        var tblLimity = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Dock = DockStyle.Fill };
        PridatLimit(tblLimity, 0, 0, _chkMinCelkem, _numMinCelkem);
        PridatLimit(tblLimity, 0, 2, _chkMaxCelkem, _numMaxCelkem);
        PridatLimit(tblLimity, 1, 0, _chkMinTyden, _numMinTyden);
        PridatLimit(tblLimity, 1, 2, _chkMaxTyden, _numMaxTyden);
        PridatLimit(tblLimity, 2, 0, _chkMinDenniTyden, _numMinDenniTyden);
        PridatLimit(tblLimity, 2, 2, _chkMinNocniTyden, _numMinNocniTyden);
        PridatLimit(tblLimity, 3, 0, _chkMaxDnuZaSebou, _numMaxDnuZaSebou);
        grpLimity.Controls.Add(tblLimity);

        hlavni.Controls.Add(grpLimity, 0, radek);
        hlavni.SetColumnSpan(grpLimity, 2);
        radek++;

        // Individuální pravidla odpočinku
        PridatRadek(hlavni, ref radek, "Individuální pravidlo:", _chkZakazDveNocni);
        PridatRadek(hlavni, ref radek, "Zákaz denní po noční:", _cmbZakazDenniPoNocni);

        // Časové omezení směn po dnech
        var grpObdobi = new GroupBox { Text = "Dočasné omezení směny v určitém období (nepovinné)", AutoSize = true, Padding = new Padding(8), Margin = new Padding(0, 6, 0, 6) };
        var pnlObdobi = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill };
        var radekPridatObdobi = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var btnPridatObdobi = new Button { Text = "+ Přidat", Width = 72, Height = 25 };
        var btnSmazatObdobi = new Button { Text = "Smazat", Width = 72, Height = 25 };

        btnPridatObdobi.Click += (_, _) =>
        {
            int odDne = (int)_numOdDne.Value;
            int doDne = (int)_numDoDne.Value;
            if (odDne > doDne)
            {
                MessageBox.Show(this, "Den 'Od' nemůže být větší než den 'Do'.", "Neplatné období", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string kod = _cmbObdobiSmena.SelectedIndex switch { 0 => "DENNI", 1 => "NOCNI", _ => "OBE" };
            _obdobi.Add(new OmezeniSmenyObdobi { OdDne = odDne, DoDne = doDne, PovolenaSmena = kod });
            ObnovSeznamObdobi();
        };

        btnSmazatObdobi.Click += (_, _) =>
        {
            if (_lstObdobi.SelectedIndex >= 0 && _lstObdobi.SelectedIndex < _obdobi.Count)
            {
                _obdobi.RemoveAt(_lstObdobi.SelectedIndex);
                ObnovSeznamObdobi();
            }
        };

        radekPridatObdobi.Controls.Add(Popisek("Od dne:"));
        radekPridatObdobi.Controls.Add(_numOdDne);
        radekPridatObdobi.Controls.Add(Popisek("Do dne:"));
        radekPridatObdobi.Controls.Add(_numDoDne);
        radekPridatObdobi.Controls.Add(_cmbObdobiSmena);
        radekPridatObdobi.Controls.Add(btnPridatObdobi);
        radekPridatObdobi.Controls.Add(btnSmazatObdobi);

        pnlObdobi.Controls.Add(radekPridatObdobi);
        pnlObdobi.Controls.Add(_lstObdobi);
        grpObdobi.Controls.Add(pnlObdobi);

        hlavni.Controls.Add(grpObdobi, 0, radek);
        hlavni.SetColumnSpan(grpObdobi, 2);
        radek++;

        // Tlačítka Uložit / Zrušit
        var panelTlacitka = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };
        var btnOk = new Button { Text = "Uložit lékaře", Width = 115, Height = 30, BackColor = Color.FromArgb(220, 245, 220) };
        var btnZrusit = new Button { Text = "Zrušit", Width = 85, Height = 30, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) => PotvrdAUloz();

        panelTlacitka.Controls.Add(btnZrusit);
        panelTlacitka.Controls.Add(btnOk);

        hlavni.Controls.Add(panelTlacitka, 0, radek);
        hlavni.SetColumnSpan(panelTlacitka, 2);

        AcceptButton = btnOk;
        CancelButton = btnZrusit;
        Controls.Add(hlavni);
    }

    private void NaplnHodnoty(Lekar l)
    {
        _txtJmeno.Text = l.Jmeno;
        _txtKvalifikace.Text = string.Join(", ", l.Kvalifikace);
        _numUvazek.Value = Math.Clamp((decimal)l.Uvazek, _numUvazek.Minimum, _numUvazek.Maximum);

        _cmbPovolenaSmena.SelectedIndex = l.PovolenaSmena.ToUpperInvariant() switch
        {
            "DENNI" => 1,
            "NOCNI" => 2,
            _ => 0
        };

        _cmbPreference.SelectedIndex = l.PreferovanaSmena.ToUpperInvariant() switch
        {
            "DENNI" => 1,
            "NOCNI" => 2,
            _ => 0
        };

        var zakazaneSet = new HashSet<string>(l.ZakazaneDnyVTydnu.Select(NormalizujDen), StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 7; i++)
            _chkDny[i].Checked = zakazaneSet.Contains(DnyKody[i]);

        _txtZakazaneDny.Text = string.Join(", ", l.ZakazaneDny.OrderBy(d => d));

        NastavLimit(_chkMinCelkem, _numMinCelkem, l.MinSmenCelkem);
        NastavLimit(_chkMaxCelkem, _numMaxCelkem, l.MaxSmenCelkem);
        NastavLimit(_chkMinTyden, _numMinTyden, l.MinSmenZaTyden);
        NastavLimit(_chkMaxTyden, _numMaxTyden, l.MaxSmenZaTyden);
        NastavLimit(_chkMinDenniTyden, _numMinDenniTyden, l.MinDennichZaTyden);
        NastavLimit(_chkMinNocniTyden, _numMinNocniTyden, l.MinNocnichZaTyden);
        NastavLimit(_chkMaxDnuZaSebou, _numMaxDnuZaSebou, l.MaxDnuZaSebou);

        _chkZakazDveNocni.Checked = l.ZakazDveNocniPoSobe;
        _cmbZakazDenniPoNocni.SelectedIndex = l.ZakazDenniPoNocni switch
        {
            true => 1,
            false => 2,
            null => 0
        };

        ObnovSeznamObdobi();
    }

    private void PotvrdAUloz()
    {
        string jmeno = _txtJmeno.Text.Trim();
        if (string.IsNullOrWhiteSpace(jmeno))
        {
            MessageBox.Show(this, "Vyplň jméno lékaře.", "Chybí jméno", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtJmeno.Focus();
            return;
        }

        if (!ZpracujSeznamDnu(_txtZakazaneDny.Text, _pocetDnu, out var zakazaneDny, out string? chybaDnu))
        {
            MessageBox.Show(this, chybaDnu, "Chyba v zakázaných dnech", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtZakazaneDny.Focus();
            return;
        }

        var zakazaneDnyTydne = new List<string>();
        for (int i = 0; i < 7; i++)
        {
            if (_chkDny[i].Checked)
                zakazaneDnyTydne.Add(DnyKody[i]);
        }

        var kvalifikace = _txtKvalifikace.Text
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(k => k.Trim())
            .Where(k => k.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Vysledek = new Lekar
        {
            Jmeno = jmeno,
            Kvalifikace = kvalifikace,
            Uvazek = (double)_numUvazek.Value,
            PovolenaSmena = _cmbPovolenaSmena.SelectedIndex switch { 1 => "DENNI", 2 => "NOCNI", _ => "OBE" },
            PreferovanaSmena = _cmbPreference.SelectedIndex switch { 1 => "DENNI", 2 => "NOCNI", _ => "ZADNA" },
            ZakazaneDnyVTydnu = zakazaneDnyTydne,
            ZakazaneDny = zakazaneDny,
            MinSmenCelkem = _chkMinCelkem.Checked ? (int)_numMinCelkem.Value : null,
            MaxSmenCelkem = _chkMaxCelkem.Checked ? (int)_numMaxCelkem.Value : null,
            MinSmenZaTyden = _chkMinTyden.Checked ? (int)_numMinTyden.Value : null,
            MaxSmenZaTyden = _chkMaxTyden.Checked ? (int)_numMaxTyden.Value : null,
            MinDennichZaTyden = _chkMinDenniTyden.Checked ? (int)_numMinDenniTyden.Value : null,
            MinNocnichZaTyden = _chkMinNocniTyden.Checked ? (int)_numMinNocniTyden.Value : null,
            MaxDnuZaSebou = _chkMaxDnuZaSebou.Checked ? (int)_numMaxDnuZaSebou.Value : null,
            ZakazDveNocniPoSobe = _chkZakazDveNocni.Checked,
            ZakazDenniPoNocni = _cmbZakazDenniPoNocni.SelectedIndex switch { 1 => true, 2 => false, _ => null },
            OmezeniSmenyPoDnech = _obdobi
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ObnovSeznamObdobi()
    {
        _lstObdobi.Items.Clear();
        foreach (var o in _obdobi)
        {
            string smena = o.PovolenaSmena.ToUpperInvariant() switch
            {
                "DENNI" => "Jen denní",
                "NOCNI" => "Jen noční",
                _ => "Obě"
            };
            _lstObdobi.Items.Add($"Dny {o.OdDne}–{o.DoDne}: {smena}");
        }
    }

    private static bool ZpracujSeznamDnu(string text, int maxDnu, out List<int> dny, out string? chyba)
    {
        dny = new List<int>();
        chyba = null;
        if (string.IsNullOrWhiteSpace(text)) return true;

        var mnozina = new SortedSet<int>();
        foreach (string cast in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (cast.Contains('-'))
            {
                string[] meze = cast.Split('-', StringSplitOptions.RemoveEmptyEntries);
                if (meze.Length != 2 || !int.TryParse(meze[0], out int odDne) || !int.TryParse(meze[1], out int doDne) || odDne > doDne)
                {
                    chyba = $"Neplatný rozsah dnů: '{cast}'. Použij formát např. 8-14.";
                    return false;
                }
                if (odDne < 1 || doDne > maxDnu)
                {
                    chyba = $"Rozsah '{cast}' je mimo plánované období 1–{maxDnu}.";
                    return false;
                }
                for (int d = odDne; d <= doDne; d++) mnozina.Add(d);
            }
            else if (int.TryParse(cast, out int den))
            {
                if (den < 1 || den > maxDnu)
                {
                    chyba = $"Den {den} je mimo plánované období 1–{maxDnu}.";
                    return false;
                }
                mnozina.Add(den);
            }
            else
            {
                chyba = $"Neplatné číslo dne: '{cast}'. Zadej čísla oddělená čárkou (např. 5, 6, 8-14).";
                return false;
            }
        }

        dny = mnozina.ToList();
        return true;
    }

    private static string NormalizujDen(string text) => text.Trim().ToLowerInvariant() switch
    {
        "po" or "pondeli" or "pondělí" => "Po",
        "ut" or "út" or "utery" or "úterý" => "Ut",
        "st" or "streda" or "středa" => "St",
        "ct" or "čt" or "ctvrtek" or "čtvrtek" => "Ct",
        "pa" or "pá" or "patek" or "pátek" => "Pa",
        "so" or "sobota" => "So",
        "ne" or "nedele" or "neděle" => "Ne",
        _ => text.Trim()
    };

    private static void PridatRadek(TableLayoutPanel tbl, ref int radek, string popisek, Control prvek)
    {
        tbl.Controls.Add(Popisek(popisek), 0, radek);
        tbl.Controls.Add(prvek, 1, radek);
        radek++;
    }

    private static void PridatLimit(TableLayoutPanel tbl, int radek, int sloupec, CheckBox chk, NumericUpDown num)
    {
        chk.Margin = new Padding(4, 5, 4, 2);
        num.Margin = new Padding(0, 2, 16, 2);
        chk.CheckedChanged += (_, _) => num.Enabled = chk.Checked;
        tbl.Controls.Add(chk, sloupec, radek);
        tbl.Controls.Add(num, sloupec + 1, radek);
    }

    private static void NastavLimit(CheckBox chk, NumericUpDown num, int? hodnota)
    {
        chk.Checked = hodnota.HasValue;
        num.Enabled = hodnota.HasValue;
        if (hodnota.HasValue)
            num.Value = Math.Clamp(hodnota.Value, (int)num.Minimum, (int)num.Maximum);
    }

    private static Label Popisek(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Padding = new Padding(0, 5, 8, 2)
    };
}

/// <summary>
/// Dialog pro přidání požadavku na kvalifikaci (např. min 1 chirurg na každou směnu).
/// </summary>
public class DialogKvalifikace : Form
{
    public PozadavekKvalifikace Vysledek { get; private set; } = new();

    private readonly ComboBox _cmbKvalifikace = new() { Width = 200 };
    private readonly NumericUpDown _numMinPocet = new() { Minimum = 1, Maximum = 50, Value = 1, Width = 65 };
    private readonly ComboBox _cmbSmena = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };

    private static readonly string[] VychoziKvalifikace =
    {
        "chirurgie", "intenzivní medicína", "anesteziologie",
        "interna", "pediatrie", "kardiologie", "neurologie", "ortopedie"
    };

    public DialogKvalifikace(IEnumerable<string> znameKvalifikace)
    {
        Text = "Přidat požadovanou kvalifikaci";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9f);
        Padding = new Padding(12);

        // Nejprve kvalifikace aktuálních lékařů, pak běžné nemocniční kvalifikace (bez duplicit)
        var vsechny = znameKvalifikace
            .Concat(VychoziKvalifikace)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string k in vsechny)
            _cmbKvalifikace.Items.Add(k);
        if (_cmbKvalifikace.Items.Count > 0) _cmbKvalifikace.SelectedIndex = 0;

        _cmbSmena.Items.AddRange(new object[] { "Obě směny", "Jen denní", "Jen noční" });
        _cmbSmena.SelectedIndex = 0;

        var pnlKval = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0) };
        pnlKval.Controls.Add(_cmbKvalifikace);
        pnlKval.Controls.Add(new Label
        {
            Text = "Vyber ze seznamu nebo napiš vlastní název",
            AutoSize = true,
            ForeColor = Color.DimGray,
            Font = new Font("Segoe UI", 8f)
        });

        var tbl = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        tbl.Controls.Add(new Label { Text = "Kvalifikace:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 0);
        tbl.Controls.Add(pnlKval, 1, 0);
        tbl.Controls.Add(new Label { Text = "Min. počet lékařů:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 1);
        tbl.Controls.Add(_numMinPocet, 1, 1);
        tbl.Controls.Add(new Label { Text = "Platí pro směnu:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 2);
        tbl.Controls.Add(_cmbSmena, 1, 2);

        var tlacitka = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        var btnOk = new Button { Text = "Přidat", Width = 85, Height = 28, BackColor = Color.FromArgb(220, 245, 220) };
        var btnZrusit = new Button { Text = "Zrušit", Width = 80, Height = 28, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) =>
        {
            string kval = _cmbKvalifikace.Text.Trim();
            if (string.IsNullOrEmpty(kval))
            {
                MessageBox.Show(this, "Vyber nebo napiš název kvalifikace.", "Chybí kvalifikace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Vysledek = new PozadavekKvalifikace
            {
                Kvalifikace = kval,
                MinPocet = (int)_numMinPocet.Value,
                Smena = _cmbSmena.SelectedIndex switch { 1 => "DENNI", 2 => "NOCNI", _ => "OBE" }
            };
            DialogResult = DialogResult.OK;
            Close();
        };

        tlacitka.Controls.Add(btnZrusit);
        tlacitka.Controls.Add(btnOk);
        tbl.Controls.Add(tlacitka, 0, 3);
        tbl.SetColumnSpan(tlacitka, 2);

        AcceptButton = btnOk;
        CancelButton = btnZrusit;
        Controls.Add(tbl);
    }
}

/// <summary>
/// Dialog pro přidání výjimky v počtu lékařů pro konkrétní den (např. Den 3 potřebuje 3 lékaře).
/// </summary>
public class DialogPozadavekDne : Form
{
    public PozadavekDne Vysledek { get; private set; } = new();

    private readonly NumericUpDown _numDen = new() { Minimum = 1, Maximum = 365, Value = 1, Width = 65 };
    private readonly CheckBox _chkDenni = new() { Text = "Denní směna (lékařů):", AutoSize = true, Checked = true };
    private readonly NumericUpDown _numDenni = new() { Minimum = 1, Maximum = 50, Value = 2, Width = 65 };
    private readonly CheckBox _chkNocni = new() { Text = "Noční směna (lékařů):", AutoSize = true };
    private readonly NumericUpDown _numNocni = new() { Minimum = 1, Maximum = 50, Value = 2, Width = 65, Enabled = false };

    public DialogPozadavekDne(int pocetDnu, int vychoziDenni, int vychoziNocni)
    {
        Text = "Výjimka počtu lékařů pro den";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9f);
        Padding = new Padding(12);

        _numDen.Maximum = Math.Max(1, pocetDnu);
        _numDenni.Value = Math.Clamp(vychoziDenni, 1, 50);
        _numNocni.Value = Math.Clamp(vychoziNocni, 1, 50);

        _chkDenni.CheckedChanged += (_, _) => _numDenni.Enabled = _chkDenni.Checked;
        _chkNocni.CheckedChanged += (_, _) => _numNocni.Enabled = _chkNocni.Checked;

        var tbl = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        tbl.Controls.Add(new Label { Text = "Číslo dne:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 0);
        tbl.Controls.Add(_numDen, 1, 0);
        tbl.Controls.Add(_chkDenni, 0, 1);
        tbl.Controls.Add(_numDenni, 1, 1);
        tbl.Controls.Add(_chkNocni, 0, 2);
        tbl.Controls.Add(_numNocni, 1, 2);

        var tlacitka = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        var btnOk = new Button { Text = "Přidat", Width = 85, Height = 28, BackColor = Color.FromArgb(220, 245, 220) };
        var btnZrusit = new Button { Text = "Zrušit", Width = 80, Height = 28, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) =>
        {
            if (!_chkDenni.Checked && !_chkNocni.Checked)
            {
                MessageBox.Show(this, "Zaškrtni alespoň denní nebo noční směnu.", "Nic není vybráno", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Vysledek = new PozadavekDne
            {
                Den = (int)_numDen.Value,
                PocetLekaruDenni = _chkDenni.Checked ? (int)_numDenni.Value : null,
                PocetLekaruNocni = _chkNocni.Checked ? (int)_numNocni.Value : null
            };
            DialogResult = DialogResult.OK;
            Close();
        };

        tlacitka.Controls.Add(btnZrusit);
        tlacitka.Controls.Add(btnOk);
        tbl.Controls.Add(tlacitka, 0, 3);
        tbl.SetColumnSpan(tlacitka, 2);

        AcceptButton = btnOk;
        CancelButton = btnZrusit;
        Controls.Add(tbl);
    }
}

/// <summary>
/// Dialog pro přidání vztahu mezi dvěma lékaři (nesmí spolu / spolu jen o víkendu).
/// </summary>
public class DialogDvojiceLekaru : Form
{
    public string Lekar1 { get; private set; } = "";
    public string Lekar2 { get; private set; } = "";

    private readonly ComboBox _cmb1 = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly ComboBox _cmb2 = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };

    public DialogDvojiceLekaru(string titulek, IList<string> jmenaLekaru)
    {
        Text = titulek;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9f);
        Padding = new Padding(12);

        foreach (string j in jmenaLekaru)
        {
            _cmb1.Items.Add(j);
            _cmb2.Items.Add(j);
        }
        if (_cmb1.Items.Count > 0) _cmb1.SelectedIndex = 0;
        if (_cmb2.Items.Count > 1) _cmb2.SelectedIndex = 1;
        else if (_cmb2.Items.Count > 0) _cmb2.SelectedIndex = 0;

        var tbl = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        tbl.Controls.Add(new Label { Text = "První lékař:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 0);
        tbl.Controls.Add(_cmb1, 1, 0);
        tbl.Controls.Add(new Label { Text = "Druhý lékař:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 1);
        tbl.Controls.Add(_cmb2, 1, 1);

        var tlacitka = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        var btnOk = new Button { Text = "Přidat", Width = 85, Height = 28, BackColor = Color.FromArgb(220, 245, 220) };
        var btnZrusit = new Button { Text = "Zrušit", Width = 80, Height = 28, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) =>
        {
            string l1 = _cmb1.SelectedItem?.ToString() ?? "";
            string l2 = _cmb2.SelectedItem?.ToString() ?? "";
            if (string.IsNullOrEmpty(l1) || string.IsNullOrEmpty(l2) || l1.Equals(l2, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Vyber dva různé lékaře.", "Neplatná dvojice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Lekar1 = l1;
            Lekar2 = l2;
            DialogResult = DialogResult.OK;
            Close();
        };

        tlacitka.Controls.Add(btnZrusit);
        tlacitka.Controls.Add(btnOk);
        tbl.Controls.Add(tlacitka, 0, 2);
        tbl.SetColumnSpan(tlacitka, 2);

        AcceptButton = btnOk;
        CancelButton = btnZrusit;
        Controls.Add(tbl);
    }
}

/// <summary>
/// Dialog pro pravidlo "Lékař smí sloužit jen s některým z vybraných kolegů".
/// </summary>
public class DialogVyzadujeKolegu : Form
{
    public PodminkaKolegy Vysledek { get; private set; } = new();

    private readonly ComboBox _cmbLekar = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    private readonly CheckedListBox _lstKolegove = new() { Width = 220, Height = 120, CheckOnClick = true };
    private readonly IList<string> _jmena;

    public DialogVyzadujeKolegu(IList<string> jmenaLekaru)
    {
        _jmena = jmenaLekaru;
        Text = "Lékař vyžaduje kolegu na směně";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 9f);
        Padding = new Padding(12);

        foreach (string j in _jmena)
            _cmbLekar.Items.Add(j);
        _cmbLekar.SelectedIndexChanged += (_, _) => ObnovSeznamKolegu();
        if (_cmbLekar.Items.Count > 0) _cmbLekar.SelectedIndex = 0;

        var tbl = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
        tbl.Controls.Add(new Label { Text = "Lékař:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 0);
        tbl.Controls.Add(_cmbLekar, 1, 0);
        tbl.Controls.Add(new Label { Text = "Musí sloužit s jedním z:", AutoSize = true, Padding = new Padding(0, 5, 8, 0) }, 0, 1);
        tbl.Controls.Add(_lstKolegove, 1, 1);

        var tlacitka = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
        var btnOk = new Button { Text = "Přidat", Width = 85, Height = 28, BackColor = Color.FromArgb(220, 245, 220) };
        var btnZrusit = new Button { Text = "Zrušit", Width = 80, Height = 28, DialogResult = DialogResult.Cancel };
        btnOk.Click += (_, _) =>
        {
            string lekar = _cmbLekar.SelectedItem?.ToString() ?? "";
            var kolegove = _lstKolegove.CheckedItems.Cast<object>().Select(x => x.ToString()!).ToList();
            if (string.IsNullOrEmpty(lekar) || kolegove.Count == 0)
            {
                MessageBox.Show(this, "Vyber lékaře a zaškrtni alespoň jednoho kolegu.", "Chybí výběr", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Vysledek = new PodminkaKolegy { Lekar = lekar, JednohoZ = kolegove };
            DialogResult = DialogResult.OK;
            Close();
        };

        tlacitka.Controls.Add(btnZrusit);
        tlacitka.Controls.Add(btnOk);
        tbl.Controls.Add(tlacitka, 0, 2);
        tbl.SetColumnSpan(tlacitka, 2);

        AcceptButton = btnOk;
        CancelButton = btnZrusit;
        Controls.Add(tbl);
    }

    private void ObnovSeznamKolegu()
    {
        string vybrany = _cmbLekar.SelectedItem?.ToString() ?? "";
        _lstKolegove.Items.Clear();
        foreach (string j in _jmena)
        {
            if (!j.Equals(vybrany, StringComparison.OrdinalIgnoreCase))
                _lstKolegove.Items.Add(j);
        }
    }
}
