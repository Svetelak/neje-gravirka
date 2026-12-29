using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App.ViewModely;

/// <summary>Odložený motiv i s tím, z čeho vznikl, aby se dal znovu upravit.</summary>
public sealed record Vrstva(UmistenyMotiv Motiv, ObrazSedi Zdroj, ObrazSedi? Puvodni, NastaveniPrevodu Prevod)
{
    public string Popis => F($"{Motiv.Nazev}\n{Motiv.Parametry.Vykon} % · {Motiv.Parametry.DobaMs} ms · {Motiv.Bitmapa.Sirka * PrikazyKz.MmNaBod:0.0} × {Motiv.Bitmapa.Vyska * PrikazyKz.MmNaBod:0.0} mm");
}

// Více motivů najednou, ořez, navázání od řádku a kontroly před pálením.
public sealed partial class HlavniViewModel
{
    private const int MezeraMotivu = 13; // 1 mm

    // --- Více motivů ---
    /// <summary>Všechny motivy dohromady; platí jen od potvrzení do konce práce.</summary>
    private (BitmapaPaleni Bitmapa, int X, int Y)? _slozeni;

    public ObservableCollection<Vrstva> Vrstvy { get; } = [];
    public bool MaVrstvy => Vrstvy.Count > 0;
    public IReadOnlyList<UmistenyMotiv> VrstvyNaPlose => _slozeni is null ? [.. Vrstvy.Select(v => v.Motiv)] : [];
    private Vrstva? _vybranaVrstva;
    public Vrstva? VybranaVrstva { get => _vybranaVrstva; set => Nastav(ref _vybranaVrstva, value); }

    public Prikaz PridatVrstvuPrikaz { get; }
    public Prikaz UpravitVrstvuPrikaz { get; }
    public Prikaz OdebratVrstvuPrikaz { get; }

    /// <summary>Mřížka, podložka a zkouška pojezdu se skládat nedají; navázaný motiv by se vypálil znovu celý.</summary>
    private bool LzeOdlozit => LzeUpravovat && MaMotiv && _zdroj is not null && _odRadku == 0;

    private void OdlozMotiv()
    {
        Vrstvy.Add(new(new(NazevMotivu, _bitmapa!, PoziceX, PoziceY, new(DobaMs, Vykon)), _zdroj!, _puvodni, Prevod));
        ZahodMotiv();
        OznamVrstvy();
    }

    private void ZahodMotiv()
    {
        _zdroj = _puvodni = null;
        _odRadku = 0;
        RezimOrezu = false;
        Bitmapa = null;
        NazevMotivu = "Vyber další motiv";
        PrepoctiPlan();
        OznamMotiv();
        OznamOdRadku();
    }

    private void UpravVrstvu()
    {
        var v = VybranaVrstva!;
        Vrstvy.Remove(v);
        VybranaVrstva = null;
        if (LzeOdlozit) OdlozMotiv();
        ZrusMrizku();
        _zdroj = v.Zdroj;
        _puvodni = v.Puvodni;
        _odRadku = 0;
        NazevMotivu = v.Motiv.Nazev;
        _zpusob = Zpusoby.First(z => z.Hodnota == v.Prevod.Zpusob);
        _kvalita = Kvality.First(k => k.Hodnota == v.Prevod.KrokRadku);
        (_jas, _kontrast, _invertovat, _stiny, _doostreni) = (v.Prevod.Jas, v.Prevod.Kontrast, v.Prevod.Invertovat, v.Prevod.Stiny, v.Prevod.Doostreni);
        _material = null;
        (_vykon, _dobaMs) = (v.Motiv.Parametry.Vykon, v.Motiv.Parametry.DobaMs);
        _sirka = v.Motiv.Bitmapa.Sirka;
        (_poziceX, _poziceY) = (v.Motiv.X, v.Motiv.Y);
        Prepocti();
        OznamVrstvy();
        Oznam(nameof(MaxSirka)); // napřed meze, aby posuvník hodnotu neořízl
        Oznam(""); // změnilo se skoro všechno
    }

    private void OznamVrstvy()
    {
        Oznam(nameof(MaVrstvy));
        Oznam(nameof(VrstvyNaPlose));
        OznamOdRadku();
        CommandManager.InvalidateRequerySuggested();
    }

    private bool OverBezVrstev()
    {
        if (!MaVrstvy) return true;
        Chyba = T("Tohle se s dalšími motivy skládat nedá. Nejdřív odeber přidané motivy.");
        return false;
    }

    /// <summary>Další motiv se dá pod už přidané, aby je nepřekryl.</summary>
    private void PolozPodVrstvy()
    {
        if (!MaVrstvy || Bitmapa is not { } b) return;
        var y = Vrstvy.Max(v => v.Motiv.Y + v.Motiv.Bitmapa.Vyska) + MezeraMotivu;
        if (y + b.Vyska <= N) PoziceY = y;
        else Upozorneni = T("Pod přidané motivy se tenhle nevejde, umísti ho ručně.");
    }

    private void Sloz()
    {
        if (!MaVrstvy) return;
        var motivy = Vrstvy.Select(v => v.Motiv).ToList();
        if (_bitmapa is { } b) motivy.Add(new(NazevMotivu, b, _poziceX, _poziceY, new(DobaMs, Vykon)));
        var (plan, x, y) = SlozenyTisk.Sloz(motivy);
        _plan = plan;
        _slozeni = (plan.Nahled, x, y);
        OznamSlozeni();
    }

    private void ZrusSlozeni()
    {
        if (_slozeni is null) return;
        _slozeni = null;
        PrepoctiPlan();
        OznamSlozeni();
    }

    private void OznamSlozeni()
    {
        Oznam(nameof(VrstvyNaPlose));
        Oznam(nameof(PoradiBodu));
        Oznam(nameof(PoziceX));
        Oznam(nameof(PoziceY));
        Oznam(nameof(Bitmapa));
        Oznam(nameof(MaMotiv));
        Oznam(nameof(OdhadCasu));
        Oznam(nameof(TextParametru));
        OznamMotiv();
    }

    // --- Ořez ---
    private ObrazSedi? _puvodni;
    private bool _rezimOrezu;
    public bool RezimOrezu { get => _rezimOrezu; private set { if (Nastav(ref _rezimOrezu, value)) Oznam(nameof(TextOrezu)); } }
    public string TextOrezu => RezimOrezu ? T("Zrušit ořez") : T("Oříznout");
    public Prikaz OriznoutPrikaz { get; }
    public Prikaz VratitOrezPrikaz { get; }

    /// <summary>Ponechá jen vybraný výřez; zadává se v bodech motivu.</summary>
    public void Orizni(Int32Rect r)
    {
        RezimOrezu = false;
        if (_zdroj is not { } z || Bitmapa is not { } b) return;
        if (r.Width < MinRozmer || r.Height < MinRozmer)
        {
            Upozorneni = T("Výřez je moc malý, motiv zůstal beze změny.");
            return;
        }
        double kx = (double)z.Sirka / b.Sirka, ky = (double)z.Vyska / b.Vyska;
        var vyrez = z.Vyrez((int)(r.X * kx), (int)(r.Y * ky), (int)Math.Round(r.Width * kx), (int)Math.Round(r.Height * ky));
        var puvodni = _puvodni ?? z;
        var (x, y) = (PoziceX + r.X, PoziceY + r.Y);
        // Výřez zůstane na místě a ve stejném měřítku.
        _sirka = r.Width;
        NastavZdroj(vyrez, NazevMotivu, puvodni, umistit: false);
        PoziceX = Math.Clamp(x, 0, N - Bitmapa.Sirka);
        PoziceY = Math.Clamp(y, 0, N - Bitmapa.Vyska);
    }

    private void VratOrez()
    {
        _sirka = (int)Math.Min(N, Math.Round((double)Sirka * _puvodni!.Sirka / _zdroj!.Sirka));
        NastavZdroj(_puvodni, NazevMotivu);
    }

    private void Otoc(Func<ObrazSedi, ObrazSedi> zmena) =>
        NastavZdroj(zmena(_zdroj!), NazevMotivu, _puvodni is null ? null : zmena(_puvodni));

    // --- Navázání od řádku ---
    private int _odRadku;
    public int OdRadku
    {
        get => _odRadku;
        set
        {
            if (!Nastav(ref _odRadku, Math.Clamp(value, 0, MaxOdRadku))) return;
            PrepoctiPlan();
            OznamOdRadku();
        }
    }
    public int MaxOdRadku => Math.Max(0, (_bitmapa?.Vyska ?? 1) - 1);
    public string TextOdRadku => _odRadku == 0 ? T("Pálí se celý motiv") : F($"Pálí se až od {_odRadku * PrikazyKz.MmNaBod:0.0} mm shora");
    public bool LzeNavazat => _mrizka is null && !_zkouskaPojezdu && MaMotiv && !MaVrstvy && _slozeni is null;

    /// <summary>Přerušená práce s jedním motivem, u které gravírka stihla nahlásit řádek.</summary>
    public bool LzePokracovatOdZastaveni => PraceViditelna && Stav is (StavPrace.Zastaveno or StavPrace.Chyba) && LzeNavazat && _radek > 0;
    public string TextNavazani => F($"Navázat od {(_radek ?? 0) * PrikazyKz.MmNaBod:0.0} mm");
    public Prikaz NavazatPrikaz { get; }

    private void Navaz()
    {
        var (radek, chyba) = (_radek!.Value, Stav == StavPrace.Chyba);
        UkonciPraci();
        OdRadku = radek;
        // Bez spojení gravírka klidně pálila dál, poslední hlášení pak neodpovídá skutečnosti.
        Upozorneni = (chyba ? T("Po ztrátě spojení mohla gravírka pálit dál. Změř na materiálu, kde pálení skončilo, a uprav to posuvníkem. ") : "")
            + T("Motivem ani materiálem nehýbej, jinak zbytek nenaváže.");
    }

    private void OznamOdRadku()
    {
        Oznam(nameof(MaxOdRadku));
        Oznam(nameof(OdRadku));
        Oznam(nameof(TextOdRadku));
        Oznam(nameof(LzeNavazat));
        Oznam(nameof(PocetBodu));
    }

    private PlanPrace VytvorPlan(ParametryPaleni parametry) => PlanPrace.OdRadku(_bitmapa!, _odRadku, parametry);

    // --- Horní kraj a silné pálení ---
    private int? RadkuNadMotivem => _zkouskaPojezdu || _plan?.PrvniRadek is not { } r ? null : PoziceY + r;
    public string? VarovaniKraje => RadkuNadMotivem is { } r && r < Rozjezd.Vyska
        ? F($"Pálení začíná {r * PrikazyKz.MmNaBod:0.0} mm od horního kraje. Stolek se před ním potřebuje rozjet aspoň 3 mm, jinak se první řádky můžou spálit přes sebe.")
        : null;
    public string TextUvolneni => VejdeSeNiz ? T("Posunout níž") : T("Zmenšit a posunout níž");
    private bool VejdeSeNiz => RadkuNadMotivem is not { } r || _bitmapa is not { } b || PoziceY + Rozjezd.Vyska - r + b.Vyska <= N;
    public Prikaz UvolnitKrajPrikaz { get; }

    private void UvolniKraj()
    {
        if (VejdeSeNiz)
        {
            PoziceY += Rozjezd.Vyska - RadkuNadMotivem!.Value;
            return;
        }
        Sirka = (int)((N - Rozjezd.Vyska) * (double)_zdroj!.Sirka / _zdroj.Vyska);
        PoziceY = N - _bitmapa!.Vyska;
    }

    public bool JeSilne => _plan?.Casti.Any(c => c.Parametry.JeSilne) == true;
    public string TextSilne => _plan?.Casti.Select(c => c.Parametry).MaxBy(p => p.Vykon * p.DobaMs) is { } p
        ? F($"Je to silné pálení ({p.Vykon} % a {p.DobaMs} ms) a chci ho. Na dřevo zatím stačilo 25 % a 10 ms.") : "";
    private bool _souhlasSilne;
    public bool SouhlasSilne { get => _souhlasSilne; set => Nastav(ref _souhlasSilne, value); }

    private void OznamKontroly()
    {
        Oznam(nameof(VarovaniKraje));
        Oznam(nameof(TextUvolneni));
        Oznam(nameof(JeSilne));
        Oznam(nameof(TextSilne));
    }
}
