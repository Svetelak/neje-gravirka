using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NejeGravirka.App.Sluzby;
using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App.ViewModely;

/// <summary>Položka nabídky, jejíž název se mění s jazykem.</summary>
public abstract class Volba(string nazev) : Zaklad
{
    public string Nazev => T(nazev);
    public void ObnovNazev() => Oznam(nameof(Nazev));
}

public sealed class Volba<THodnota>(string nazev, THodnota hodnota) : Volba(nazev)
{
    public THodnota Hodnota { get; } = hodnota;
}

/// <param name="Port">null = simulátor</param>
public sealed record Zarizeni(string Nazev, string? Port);

public sealed partial class HlavniViewModel : Zaklad, IAsyncDisposable
{
    private const int N = PrikazyKz.VelikostPlochy;
    private const int MinRozmer = 8;

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Stopwatch _hodiny = Stopwatch.StartNew();
    private SimulatorKz? _simulator;
    private GravirkaKlient? _klient;

    private ObrazSedi? _zdroj;
    private PlynulyPrubeh? _prubeh;
    private TestovaciMrizka? _mrizka;
    private int _pocetHlaseni;
    private int? _radek;
    private bool _zkouskaPojezdu;
    private int _cast;
    private double _trvaniMs, _posledniSnimekMs;
    private bool _presunObrysuCeka;
    private readonly UlozisteMaterialu _uloziste;
    private readonly string _cestaZaznamu;
    private ZaznamKomunikace? _zaznam;

    public HlavniViewModel(string? slozkaDat = null)
    {
        slozkaDat ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NejeGravirka");
        _uloziste = new(Path.Combine(slozkaDat, "materialy.json"));
        _cestaZaznamu = Path.Combine(slozkaDat, "komunikace.log");
        _souborNastaveni = new(Path.Combine(slozkaDat, "nastaveni.json"));
        _souborHistorie = new(Path.Combine(slozkaDat, "historie.json"));
        NactiMaterialy();
        VelikostPolicka = VelikostiPolicek[0];
        _zpusob = Zpusoby[0];
        _kvalita = Kvality[0];
        _material = Materialy[0];
        (_vykon, _dobaMs) = (_material.Vykon, _material.DobaMs);
        _rychlostSimulace = RychlostiSimulace[2];
        _pismo = Pisma.FirstOrDefault(p => p.Source == "Segoe UI") ?? Pisma[0];
        NactiNastaveni();
        _chybaNacteni = Chyba;

        PouzitTextPrikaz = new(() => PouzijText(), () => LzeUpravovat && !string.IsNullOrWhiteSpace(Text));
        OtocitPrikaz = new(() => Otoc(z => z.OtocVpravo()), MaZdrojALzeUpravovat);
        ZrcadlitPrikaz = new(() => Otoc(z => z.ZrcadliVodorovne()), MaZdrojALzeUpravovat);
        OriznoutPrikaz = new(() => RezimOrezu = !RezimOrezu, MaZdrojALzeUpravovat);
        VratitOrezPrikaz = new(VratOrez, () => _puvodni is not null && MaZdrojALzeUpravovat());
        PridatVrstvuPrikaz = new(OdlozMotiv, () => LzeOdlozit);
        UpravitVrstvuPrikaz = new(UpravVrstvu, () => VybranaVrstva is not null && LzeUpravovat);
        OdebratVrstvuPrikaz = new(() => { Vrstvy.Remove(VybranaVrstva!); OznamVrstvy(); }, () => VybranaVrstva is not null && LzeUpravovat);
        NavazatPrikaz = new(Navaz, () => LzePokracovatOdZastaveni);
        UvolnitKrajPrikaz = new(UvolniKraj, () => LzePresouvat() && _odRadku == 0 && VarovaniKraje is not null && (VejdeSeNiz || _zdroj is not null));
        PouzitZHistoriePrikaz = new(PouzijZHistorie, () => VybranyTisk is not null && !PraceViditelna);
        NaStredPrikaz = new(Vystred, LzePresouvat);
        VlevoPrikaz = new(() => PoziceX = Meze.X, LzePresouvat);
        VpravoPrikaz = new(() => PoziceX = Meze.Pravy - Bitmapa!.Sirka, LzePresouvat);
        NahoruPrikaz = new(() => PoziceY = Meze.Y, LzePresouvat);
        DoluPrikaz = new(() => PoziceY = Meze.Dolni - Bitmapa!.Vyska, LzePresouvat);
        ObrysPrikaz = new(PrepniObrysAsync, () => MaMotiv && LzeZacit && !Zamerovani);
        ZameritPrikaz = new(() => ZacniZamerovatAsync(MaMotiv ? PoziceX + Bitmapa!.Sirka / 2 : N / 2, MaMotiv ? PoziceY + Bitmapa!.Vyska / 2 : N / 2),
            () => !PraceViditelna && LzeZacit && !Zamerovani);
        LaserDoprostredPrikaz = new(LaserDoprostredAsync, () => !PraceViditelna && LzeZacit);
        ZameritStredPrikaz = new(() => DokonciZamereniAsync(Zamereni.NaStred(_znacka)), () => Zamerovani);
        ZameritRohPrikaz = new(ZameritRohAsync, () => Zamerovani);
        ZrusitZamerovaniPrikaz = new(() => Hlidej(VypniObrysAsync), () => Zamerovani);
        ZapomenoutZamereniPrikaz = new(() => NastavZamereni(null), () => MaZamereni && !PraceViditelna);
        PripravitPrikaz = new(PripravAsync, () => (PocetBodu > 0 || MaVrstvy) && !PraceViditelna && LzeZacit && !Zamerovani);
        ZrusitPotvrzeniPrikaz = new(() => { PotvrzeniViditelne = false; ZrusSlozeni(); return Hlidej(VypniObrysAsync); });
        UpravitPolohuPrikaz = new(UpravPolohuAsync);
        SpustitPrikaz = new(SpustAsync, () => Souhlas && ObrysSedi && Obrys && (!JeSilne || SouhlasSilne));
        PauzaPrikaz = new(() => Hlidej(Stav == StavPrace.Pozastaveno ? _klient!.PokracujAsync : _klient!.PozastavAsync),
            () => Stav is StavPrace.Paleni or StavPrace.Pozastaveno);
        ZastavitPrikaz = new(ZastavAsync, () => Pracuje);
        NovaPracePrikaz = new(UkonciPraci, () => PraceViditelna && !Pracuje);
        PripojitPrikaz = new(PripojAsync, () => LzeMenitZarizeni);
        ObnovZarizeni();
        MrizkaPrikaz = new(VytvorMrizku, () => LzeUpravovat);
        PouzitPriPaleniPrikaz = new(PouzijPriPaleniAsync, () => LzeMenitPriPaleni && (Vykon, DobaMs) != (Pouzite.Vykon, Pouzite.DobaMs) && (!JeSilnaZmena || SouhlasZmeny));
        ZkouskaPojezduPrikaz = new(VytvorZkouskuPojezdu, () => LzeUpravovat);
        PodlozkaPrikaz = new(VytvorPodlozku, () => LzeUpravovat);
        UlozitMaterialPrikaz = new(UlozMaterial, () => !string.IsNullOrWhiteSpace(NazevMaterialu));
        PrepnoutJazykPrikaz = new(PrepniJazyk);
        SmazatMaterialPrikaz = new(SmazMaterial, () => Material is { } m && !ZakladniMaterialy.Contains(m));
    }

    // --- Nabídky ---
    public Volba<ZpusobPrevodu>[] Zpusoby { get; } =
    [
        new("Fotografie (Floyd–Steinberg)", ZpusobPrevodu.FloydSteinberg),
        new("Fotografie kontrastní (Atkinson)", ZpusobPrevodu.Atkinson),
        new("Tiskový rastr", ZpusobPrevodu.Rastr),
        new("Kresba, logo, text (práh)", ZpusobPrevodu.Prah)
    ];

    public Volba<int>[] Kvality { get; } = [new("Jemná – každý řádek", 1), new("Normální – každý druhý", 2), new("Náhled – každý třetí", 3)];

    // První je vyzkoušený na téhle gravírce, ostatní jsou z ukázek HomoFaciens pro KZ3000 a jsou mnohem silnější.
    private static readonly Material[] ZakladniMaterialy =
    [
        new("Dřevo", 10, 25),
        new("Překližka – silně", 20, 70), new("Koženka – silně", 20, 70), new("Papír – vyřezání", 30, 70), new("Lepicí fólie – vyřezání", 35, 70)
    ];

    public ObservableCollection<Material> Materialy { get; } = [.. ZakladniMaterialy];

    public Volba<double>[] RychlostiSimulace { get; } = [new("1× (skutečná)", 1), new("10×", 10), new("60×", 60), new("300×", 300)];
    public FontFamily[] Pisma { get; } = [.. Fonts.SystemFontFamilies.OrderBy(p => p.Source)];

    // --- Zařízení ---
    private Zarizeni[] _zarizeni = [];
    public Zarizeni[] SeznamZarizeni { get => _zarizeni; private set => Nastav(ref _zarizeni, value); }
    private Zarizeni? _vybraneZarizeni;
    public Zarizeni? VybraneZarizeni { get => _vybraneZarizeni; set => Nastav(ref _vybraneZarizeni, value); }
    public bool JeSimulator => _simulator is not null;
    public bool LzeMenitZarizeni => !_pripojuji && LzeUpravovat;
    private bool _pripojuji;
    private string? _chybaNacteni;

    // --- Motiv ---
    private string _nazevMotivu = "Zatím žádný motiv";
    public string NazevMotivu { get => T(_nazevMotivu); private set => Nastav(ref _nazevMotivu, value); }

    private BitmapaPaleni? _bitmapa;
    public BitmapaPaleni? Bitmapa { get => _slozeni?.Bitmapa ?? _bitmapa; private set { if (Nastav(ref _bitmapa, value)) Oznam(nameof(MaMotiv)); } }
    public bool MaMotiv => Bitmapa is not null;
    public int PocetBodu => _plan?.PoradiBodu.Length ?? 0;

    private PlanPrace? _plan;
    public int[]? PoradiBodu => _plan?.PoradiBodu;
    public bool JeMrizka => _mrizka is not null;
    private Int32Rect? _vyber;
    public Int32Rect? Vyber { get => _vyber; private set => Nastav(ref _vyber, value); }

    public string MrizkaVykony { get; set; } = "5, 10, 20, 30";
    public string MrizkaDoby { get; set; } = "5, 10, 20";
    public Volba<int>[] VelikostiPolicek { get; } = [new("2 mm", 27), new("3 mm", 40), new("4 mm", 53)];
    public Volba<int> VelikostPolicka { get; set; }

    private int _poziceX, _poziceY, _sirka = 300;
    public int PoziceX { get => _slozeni?.X ?? _poziceX; set { if (_slozeni is null && Nastav(ref _poziceX, value)) PriPresunu(); } }
    public int PoziceY { get => _slozeni?.Y ?? _poziceY; set { if (_slozeni is null && Nastav(ref _poziceY, value)) PriPresunu(); } }

    public int Sirka
    {
        get => _sirka;
        set
        {
            if (!Nastav(ref _sirka, Math.Clamp(value, MinRozmer, MaxSirka))) return;
            _odRadku = 0; // řádky se posunuly
            Prepocti();
        }
    }

    public int MaxSirka => _zdroj is null ? N : Math.Clamp((int)(N * Math.Min(1.0, (double)_zdroj.Sirka / _zdroj.Vyska)), MinRozmer, N);
    public string PopisRozmeru => Bitmapa is not { } b ? "–"
        : F($"{b.Sirka * PrikazyKz.MmNaBod:0.0} × {b.Vyska * PrikazyKz.MmNaBod:0.0} mm, od rohu {PoziceX * PrikazyKz.MmNaBod:0.0}; {PoziceY * PrikazyKz.MmNaBod:0.0} mm");

    private Volba<ZpusobPrevodu> _zpusob;
    public Volba<ZpusobPrevodu> Zpusob { get => _zpusob; set { if (Nastav(ref _zpusob, value)) Prepocti(); } }
    private int _jas, _kontrast;
    public int Jas { get => _jas; set { if (Nastav(ref _jas, value)) Prepocti(); } }
    public int Kontrast { get => _kontrast; set { if (Nastav(ref _kontrast, value)) Prepocti(); } }
    private int _stiny, _doostreni;
    public int Stiny { get => _stiny; set { if (Nastav(ref _stiny, value)) Prepocti(); } }
    public int Doostreni { get => _doostreni; set { if (Nastav(ref _doostreni, value)) Prepocti(); } }
    private Volba<int> _kvalita;
    public Volba<int> Kvalita { get => _kvalita; set { if (Nastav(ref _kvalita, value)) Prepocti(); } }
    private NastaveniPrevodu Prevod => new(Zpusob.Hodnota, Jas, Kontrast, Invertovat, Stiny, Doostreni, Kvalita.Hodnota);
    private bool _invertovat;
    public bool Invertovat { get => _invertovat; set { if (Nastav(ref _invertovat, value)) Prepocti(); } }

    private string _text = "";
    public string Text { get => _text; set => Nastav(ref _text, value); }
    private FontFamily _pismo;
    public FontFamily Pismo { get => _pismo; set => Nastav(ref _pismo, value); }
    private bool _tucne = true, _kurziva;
    public bool Tucne { get => _tucne; set => Nastav(ref _tucne, value); }
    public bool Kurziva { get => _kurziva; set => Nastav(ref _kurziva, value); }

    // --- Zaměření materiálu ---
    private Vymera _znacka;
    private Vymera? _levyHorni;
    private Zamereni? _zamereni;
    private string? _upozorneni;
    private bool _zamerovani;

    /// <summary>Laser svítí na jednom bodu, se kterým uživatel jezdí po materiálu.</summary>
    public bool Zamerovani { get => _zamerovani; private set { if (Nastav(ref _zamerovani, value)) { OznamZamereni(); CommandManager.InvalidateRequerySuggested(); } } }
    public bool MaZamereni => _zamereni is not null;
    public Int32Rect? Znacka => Zamerovani ? NaRect(_znacka) : null;

    /// <summary>Zaměřený materiál; při hledání druhého rohu průběžný náhled.</summary>
    public Int32Rect? ObrysMaterialu => Zamerovani
        ? _levyHorni is { } r && _znacka.X > r.X && _znacka.Y > r.Y ? NaRect(Zamereni.ZRohu(r, _znacka).Oblast) : null
        : _zamereni is { JeMaterial: true } z ? NaRect(z.Oblast) : null;

    public string TextZnacky => F($"Laser {_znacka.X * PrikazyKz.MmNaBod:0.0}; {_znacka.Y * PrikazyKz.MmNaBod:0.0} mm od rohu");
    public string TextRohu => _levyHorni is null ? T("Tady je levý horní roh") : T("Tady je pravý dolní roh");
    public string TextZamereni => _zamereni switch
    {
        null => "",
        { JeMaterial: true, Oblast: var o } => F($"Zaměřený materiál {o.Sirka * PrikazyKz.MmNaBod:0.0} × {o.Vyska * PrikazyKz.MmNaBod:0.0} mm"),
        _ => T("Střed tisku je zaměřený")
    };
    public string? Upozorneni { get => _upozorneni; private set => Nastav(ref _upozorneni, value); }

    // --- Pálení ---
    private Material? _material;
    public Material? Material
    {
        get => _material;
        set
        {
            if (!Nastav(ref _material, value) || value is null) return;
            _vykon = value.Vykon;
            Oznam(nameof(Vykon));
            _dobaMs = value.DobaMs;
            Oznam(nameof(DobaMs));
            PrepoctiPlan();
        }
    }

    private string _nazevMaterialu = "";
    public string NazevMaterialu { get => _nazevMaterialu; set => Nastav(ref _nazevMaterialu, value); }

    private int _vykon, _dobaMs;
    public int Vykon { get => _vykon; set { if (Nastav(ref _vykon, value)) { ZrusMaterial(); PrepoctiPlan(); } } }
    public int DobaMs { get => _dobaMs; set { if (Nastav(ref _dobaMs, value)) { ZrusMaterial(); PrepoctiPlan(); } } }
    /// <summary>U mřížky má každé políčko vlastní hodnoty, proto se za běhu nemění.</summary>
    public bool LzeMenitPriPaleni => PraceViditelna && _mrizka is null && !_zkouskaPojezdu && _plan is { Casti.Count: 1 } && Stav is (StavPrace.Paleni or StavPrace.Pozastaveno);
    public bool LzeMenitHodnoty => !Pracuje || LzeMenitPriPaleni;
    private ParametryPaleni Pouzite => _plan!.Casti[0].Parametry;
    public string TextPouzitych => LzeMenitPriPaleni ? F($"Teď se pálí {Pouzite.Vykon} % a {Pouzite.DobaMs} ms") : "";
    /// <summary>Zesílení nad mez se musí potvrdit i během pálení.</summary>
    public bool JeSilnaZmena => LzeMenitPriPaleni && new ParametryPaleni(DobaMs, Vykon).JeSilne && Vykon * DobaMs > Pouzite.Vykon * Pouzite.DobaMs;
    public string TextSilneZmeny => F($"Je to silné pálení ({Vykon} % a {DobaMs} ms) a chci ho.");
    private bool _souhlasZmeny;
    public bool SouhlasZmeny { get => _souhlasZmeny; set => Nastav(ref _souhlasZmeny, value); }
    public string OdhadCasu => _plan is { PoradiBodu.Length: > 0 } p ? F($"asi {Cas(p.CelkemMs)}") : "–";
    public string TextParametru => _slozeni is not null && _plan!.Casti.Count > 1 ? F($"Počet motivů: {_plan.Casti.Count}, každý se svými hodnotami · {OdhadCasu}")
        : _zkouskaPojezdu ? F($"Zkouška pojezdu, tři čáry 15 mm · {OdhadCasu}")
        : JeMrizka ? F($"Mřížka {_mrizka!.Policka.Count} políček · {OdhadCasu}") : F($"{(_plan?.Casti[0].Parametry.Vykon ?? Vykon)} % · {(_plan?.Casti[0].Parametry.DobaMs ?? DobaMs)} ms na bod · {OdhadCasu}") + (_odRadku > 0 ? "\n" + TextOdRadku : "");

    private Volba<double> _rychlostSimulace;
    public Volba<double> RychlostSimulace
    {
        get => _rychlostSimulace;
        set { if (Nastav(ref _rychlostSimulace, value) && _simulator is not null) _simulator.Zrychleni = value.Hodnota; }
    }

    // --- Stav a průběh ---
    private StavPrace _stav = StavPrace.Odpojeno;
    public StavPrace Stav { get => _stav; private set => Nastav(ref _stav, value); }
    public bool Pracuje => Stav is StavPrace.Nahravani or StavPrace.Paleni or StavPrace.Pozastaveno or StavPrace.DalsiCast;
    public bool LaserSviti => Stav == StavPrace.Paleni;
    public bool LzeUpravovat => !PraceViditelna && !Obrys;
    private Func<string> _popisZarizeni = () => T("Připojuji…");
    public string PopisZarizeni => _popisZarizeni();
    private int? _teplota;
    public string TextTeploty => _teplota is { } t ? $"{t} °C" : "–";

    private bool _praceViditelna;
    public bool PraceViditelna { get => _praceViditelna; private set { if (Nastav(ref _praceViditelna, value)) { Oznam(nameof(LzeUpravovat)); Oznam(nameof(LzeMenitZarizeni)); } } }
    private bool _obrys;
    public bool Obrys { get => _obrys; private set { if (Nastav(ref _obrys, value)) { Oznam(nameof(LzeUpravovat)); Oznam(nameof(LzeMenitZarizeni)); Oznam(nameof(TextObrysu)); CommandManager.InvalidateRequerySuggested(); } } }
    public string TextObrysu => Obrys ? T("Vypnout obrys") : T("Ukázat obrys");
    private int _hotovo = -1;
    public int Hotovo { get => _hotovo; private set => Nastav(ref _hotovo, value); }
    private double _postup;
    public double Postup { get => _postup; private set { if (Nastav(ref _postup, value)) Oznam(nameof(TextPostupu)); } }
    public string TextPostupu => $"{Math.Floor(Postup * 100):0} %";
    public string TextUplynulo => Cas(_trvaniMs);
    public string TextZbyva => Stav switch
    {
        _ when !Pracuje || _plan is null => Cas(0),
        StavPrace.Nahravani when _cast == 0 => "–",
        _ => Cas((_prubeh?.ZbyvaMs ?? _plan.Casti[_cast].Draha.CelkemMs) + _plan.MsPo(_cast))
    };
    /// <summary>Jen odpočítaná poloha; při porovnání se skutečným stolkem prozradí, že stojí.</summary>
    public string TextStolku => _radek is { } r ? F($"{r * PrikazyKz.MmNaBod:0.0} z {(Bitmapa?.Vyska ?? 0) * PrikazyKz.MmNaBod:0.0} mm") : "–";
    public string TextBodu => F($"{Math.Max(0, Hotovo):N0} / {PocetBodu:N0}");
    public string TextStavu => Stav switch
    {
        StavPrace.Nahravani when _cast == 0 => T("Čekám na gravírku a nahrávám motiv"),
        StavPrace.Paleni when _prubeh?.JeOdhad == true => T("Gravírka nehlásí, že pálí. Když laser nejede, vypni ji vypínačem."),
        StavPrace.Paleni or StavPrace.DalsiCast or StavPrace.Nahravani => T("Gravíruji") + PopisCasti,
        StavPrace.Pozastaveno => T("Pozastaveno") + PopisCasti,
        StavPrace.Dokonceno => JeMrizka ? T("Hotovo – klikni na nejhezčí políčko") : T("Hotovo"),
        StavPrace.Zastaveno => T("Zastaveno"),
        StavPrace.Chyba => T("Chyba spojení"),
        _ => ""
    };
    private string PopisCasti => _zkouskaPojezdu ? F($" – čára {_cast + 1} ze 3") + (_cast == 0 ? T(" (neviditelná, sleduj stolek)") : "")
        : _mrizka is null && _plan is { Casti.Count: > 1 } ? F($" – motiv {_cast + 1} z {_plan.Casti.Count}")
        : _mrizka is null || _plan is null ? ""
        : _cast == 0 ? T(" – popisky")
        : F($" – políčko {_cast} z {_plan.Casti.Count - 1} ({_plan.Casti[_cast].Parametry.Vykon} %, {_plan.Casti[_cast].Parametry.DobaMs} ms)");
    public string TextPauzy => Stav == StavPrace.Pozastaveno ? T("Pokračovat") : T("Pozastavit");

    public string TextPotvrzeni => JeSimulator
        ? T("Připojený je simulátor, takže se nic skutečně nevypálí.")
        : T("Laser začne pálit sám, jakmile se motiv nahraje. Zkontroluj, že je materiál na místě.");

    private bool _potvrzeniViditelne, _souhlas, _obrysSedi;
    public bool PotvrzeniViditelne { get => _potvrzeniViditelne; private set => Nastav(ref _potvrzeniViditelne, value); }
    public bool Souhlas { get => _souhlas; set => Nastav(ref _souhlas, value); }
    public bool ObrysSedi { get => _obrysSedi; set => Nastav(ref _obrysSedi, value); }
    private string? _chyba;
    public string? Chyba { get => _chyba; set => Nastav(ref _chyba, value); }

    public Prikaz PouzitTextPrikaz { get; }
    public Prikaz OtocitPrikaz { get; }
    public Prikaz ZrcadlitPrikaz { get; }
    public Prikaz NaStredPrikaz { get; }
    public Prikaz VlevoPrikaz { get; }
    public Prikaz VpravoPrikaz { get; }
    public Prikaz NahoruPrikaz { get; }
    public Prikaz DoluPrikaz { get; }
    public Prikaz ObrysPrikaz { get; }
    public Prikaz ZameritPrikaz { get; }
    public Prikaz LaserDoprostredPrikaz { get; }
    public Prikaz ZameritStredPrikaz { get; }
    public Prikaz ZameritRohPrikaz { get; }
    public Prikaz ZrusitZamerovaniPrikaz { get; }
    public Prikaz ZapomenoutZamereniPrikaz { get; }
    public Prikaz PripravitPrikaz { get; }
    public Prikaz ZrusitPotvrzeniPrikaz { get; }
    public Prikaz UpravitPolohuPrikaz { get; }
    public Prikaz SpustitPrikaz { get; }
    public Prikaz PauzaPrikaz { get; }
    public Prikaz ZastavitPrikaz { get; }
    public Prikaz NovaPracePrikaz { get; }
    public Prikaz PripojitPrikaz { get; }
    public Prikaz MrizkaPrikaz { get; }
    public Prikaz PouzitPriPaleniPrikaz { get; }
    public Prikaz ZkouskaPojezduPrikaz { get; }
    public Prikaz PodlozkaPrikaz { get; }
    public Prikaz UlozitMaterialPrikaz { get; }
    public Prikaz SmazatMaterialPrikaz { get; }

    public async Task PripojAsync()
    {
        if (_pripojuji || VybraneZarizeni is not { } zarizeni) return;
        _pripojuji = true;
        Oznam(nameof(LzeMenitZarizeni));
        await Hlidej(async () =>
        {
            await OdpojAsync();
            NastavPopis(() => T("Připojuji…"));
            IPrenos prenos;
            if (zarizeni.Port is null)
            {
                _simulator = new() { SkutecnaRychlostLinky = true, Zrychleni = RychlostSimulace.Hodnota };
                _simulator.Spust();
                prenos = _simulator;
            }
            else prenos = await Task.Run(() => new SeriovyPrenos(zarizeni.Port));

            var klient = _klient = new GravirkaKlient(prenos) { Zaznam = zarizeni.Port is null ? null : OtevriZaznam() };
            klient.StavZmenen += s => ProKlienta(klient, () => ZmenStav(s));
            klient.ZpravaPrijata += z => ProKlienta(klient, () => ZpracujZpravu(z));
            klient.CastZahajena += i => ProKlienta(klient, () => ZacniCast(i));
            klient.NahranoZmeneno += p => ProKlienta(klient, () => { if (Stav == StavPrace.Nahravani && _cast == 0) Postup = p; });
            await klient.PripojAsync();
            NastavPopis(() => F($"{NazevZarizeni(zarizeni.Port)}: model {klient.Info!.Model}, firmware {klient.Info.Firmware}"));
        });
        if (Chyba is not null)
        {
            var chyba = Chyba;
            await Hlidej(OdpojAsync);
            NastavPopis(() => T("Nepřipojeno"));
            Chyba = chyba;
        }
        // Připojení po startu by hlášku o nenačtených souborech hned smazalo.
        Chyba ??= _chybaNacteni;
        _chybaNacteni = null;
        _pripojuji = false;
        Oznam(nameof(LzeMenitZarizeni));
        CommandManager.InvalidateRequerySuggested();
    }

    private static string NazevZarizeni(string? port) => port is null ? T("Simulátor") : F($"Gravírka {port}");

    /// <summary>Znovu načte sériové porty a zachová výběr.</summary>
    public void ObnovZarizeni()
    {
        var port = VybraneZarizeni?.Port;
        SeznamZarizeni = [new(NazevZarizeni(null), null), .. SeriovyPrenos.DostupnePorty().Select(p => new Zarizeni(NazevZarizeni(p), p))];
        VybraneZarizeni = SeznamZarizeni.FirstOrDefault(z => z.Port == port) ?? SeznamZarizeni[0];
    }

    public void OtevriSoubor(string cesta)
    {
        if (!LzeUpravovat) return;
        try
        {
            NastavZdroj(NacitaniObrazu.ZeSouboru(cesta), Path.GetFileName(cesta));
            Chyba = null;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException
                                      or UnauthorizedAccessException or ArgumentException or InvalidOperationException
                                      or System.Xml.XmlException or FormatException or System.Runtime.InteropServices.COMException)
        {
            Chyba = F($"Obrázek se nepodařilo otevřít: {e.Message}");
        }
    }

    public Task ZastavAsync() => Hlidej(() => _klient?.ZastavAsync() ?? Task.CompletedTask);

    /// <summary>Volá se každý snímek; vrací true, dokud je co animovat.</summary>
    public bool Snimek()
    {
        var ted = _hodiny.Elapsed.TotalMilliseconds;
        if (Pracuje && Stav != StavPrace.Pozastaveno && (_cast > 0 || _prubeh is not null)) _trvaniMs += ted - _posledniSnimekMs;
        if (_prubeh is not null && Stav is StavPrace.Paleni or StavPrace.Pozastaveno)
        {
            _prubeh.Posun(ted, Stav == StavPrace.Pozastaveno);
            Hotovo = _plan!.BoduPred(_cast) + _prubeh.Hotovo;
            Postup = (_plan.MsPred(_cast) + _prubeh.Podil * _plan.Casti[_cast].Draha.CelkemMs) / _plan.CelkemMs;
            OznamTexty();
        }
        _posledniSnimekMs = ted;
        return PraceViditelna || Obrys;
    }

    public async ValueTask DisposeAsync()
    {
        UlozNastaveni();
        await Hlidej(OdpojAsync);
    }

    private bool LzeZacit => !_pripojuji && _klient?.LzeZacit == true;

    /// <summary>Záznam je jen pomůcka, bez něj se gravírka připojí také.</summary>
    private Action<string>? OtevriZaznam()
    {
        try { return (_zaznam = new ZaznamKomunikace(_cestaZaznamu)).Zapis; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private async Task OdpojAsync()
    {
        if (_klient is not { } klient) return;
        try
        {
            await klient.VypniObrysAsync();
            await klient.ZastavAsync();
        }
        catch (IOException) { } // spojení už neexistuje
        finally
        {
            // Zprávy odpojeného zařízení se zahazují, konec práce by se do historie nedostal.
            PriKonciPrace(klient.Stav is StavPrace.Dokonceno or StavPrace.Chyba ? klient.Stav : StavPrace.Zastaveno);
            _klient = null;
            _simulator = null;
            await klient.DisposeAsync();
            _zaznam?.Dispose();
            _zaznam = null;
            _teplota = null;
            // Po novém připojení nemusí poloha odpovídat materiálu.
            NastavZamereni(null);
            Oznam(nameof(TextTeploty));
            NastavPopis(() => T("Nepřipojeno"));
            ZmenStav(StavPrace.Odpojeno);
        }
    }

    private void NastavPopis(Func<string> popis)
    {
        _popisZarizeni = popis;
        Oznam(nameof(PopisZarizeni));
        Oznam(nameof(JeSimulator));
        Oznam(nameof(TextPotvrzeni));
    }

    // Zprávy od právě odpojeného zařízení se zahodí.
    private void ProKlienta(GravirkaKlient klient, Action akce) =>
        _dispatcher.BeginInvoke(() => { if (klient == _klient) akce(); });

    private bool MaZdrojALzeUpravovat() => _zdroj is not null && LzeUpravovat;

    private void ZrusMaterial()
    {
        _material = null;
        Oznam(nameof(Material));
    }

    private void PouzijText()
    {
        try
        {
            var obraz = NacitaniObrazu.ZTextu(Text.Trim(), Pismo, Tucne, Kurziva);
            _zpusob = Zpusoby.First(z => z.Hodnota == ZpusobPrevodu.Prah);
            Oznam(nameof(Zpusob));
            // Vynechané řádky by písmo proděravěly.
            _kvalita = Kvality[0];
            Oznam(nameof(Kvalita));
            NastavZdroj(obraz, "Text: " + Text.Trim().ReplaceLineEndings(" "));
            Chyba = null;
        }
        catch (InvalidOperationException e) { Chyba = e.Message; }
    }

    private void NastavZdroj(ObrazSedi zdroj, string nazev, ObrazSedi? puvodni = null, bool umistit = true)
    {
        _zdroj = zdroj;
        _puvodni = puvodni;
        _odRadku = 0;
        RezimOrezu = false;
        ZrusMrizku();
        NazevMotivu = nazev;
        Oznam(nameof(MaxSirka));
        _sirka = Math.Clamp(_sirka, MinRozmer, MaxSirka);
        Oznam(nameof(Sirka));
        Prepocti();
        if (!umistit) return;
        UmistiMotiv();
        PolozPodVrstvy();
    }

    private void Prepocti()
    {
        if (_zdroj is null) return;
        var vyska = Math.Clamp((int)Math.Round((double)Sirka * _zdroj.Vyska / _zdroj.Sirka), 1, N);
        // Pozice napřed, aby motiv ani na okamžik nepřesahoval plochu.
        PoziceX = Math.Clamp(PoziceX, 0, N - Sirka);
        PoziceY = Math.Clamp(PoziceY, 0, N - vyska);
        Bitmapa = PrevodObrazu.Preved(_zdroj, Sirka, vyska, Prevod);
        PrepoctiPlan();
        OznamMotiv();
        OznamOdRadku();
        PriPresunu();
    }

    private void PrepoctiPlan()
    {
        // Mřížka má vlastní hodnoty pro každé políčko, posuvníky ji nemění.
        // Během práce platí rozjetý plán, dokud změnu nepotvrdí tlačítko Použít.
        if (PraceViditelna || _slozeni is not null)
        {
            OznamZmenuPriPaleni();
            return;
        }
        if (_mrizka is null && !_zkouskaPojezdu) _plan = _bitmapa is null ? null : VytvorPlan(new(DobaMs, Vykon));
        Oznam(nameof(PoradiBodu));
        Oznam(nameof(OdhadCasu));
        Oznam(nameof(TextParametru));
        OznamKontroly();
    }

    private void OznamMotiv()
    {
        Oznam(nameof(PopisRozmeru));
        Oznam(nameof(PocetBodu));
    }

    private void ZrusMrizku()
    {
        _mrizka = null;
        _zkouskaPojezdu = false;
        Vyber = null;
        Oznam(nameof(JeMrizka));
    }

    private void NastavHotovyMotiv(BitmapaPaleni bitmapa, string nazev)
    {
        _zdroj = _puvodni = null;
        _odRadku = 0;
        RezimOrezu = false;
        NazevMotivu = nazev;
        // Napřed na roh, aby větší motiv ani na okamžik nepřesahoval plochu.
        PoziceX = PoziceY = 0;
        Bitmapa = bitmapa;
        PrepoctiPlan();
        Vystred();
        OznamMotiv();
        Oznam(nameof(JeMrizka));
        OznamOdRadku();
        Chyba = null;
    }

    private void VytvorMrizku()
    {
        if (!OverBezVrstev()) return;
        try
        {
            var mrizka = TestovaciMrizka.Vytvor(Cisla(MrizkaVykony, T("Výkon")), Cisla(MrizkaDoby, T("Doba pálení")), VelikostPolicka.Hodnota);
            ZrusMrizku();
            _mrizka = mrizka;
            _plan = mrizka.Plan;
            NastavHotovyMotiv(mrizka.Plan.Nahled, "Testovací mřížka");
        }
        catch (ArgumentException e) { Chyba = e.Message; }
    }

    /// <summary>Pošle hodnoty posuvníků do běžícího nebo pozastaveného pálení; platí pro zbytek motivu.</summary>
    private Task PouzijPriPaleniAsync() => Hlidej(async () =>
    {
        var klient = _klient!;
        var nove = new ParametryPaleni(DobaMs, Vykon);
        if (!await klient.ZmenParametryAsync(nove))
        {
            Chyba = T("Gravírka změnu nepotvrdila, pálí se dál s původními hodnotami.");
            return;
        }
        if (klient != _klient || !LzeMenitPriPaleni) return;
        // Nový čas na bod mění odhad zbytku, vypálené body zůstávají.
        var c = _plan!.Casti[0];
        _plan = new(_plan.Nahled.Sirka, _plan.Nahled.Vyska, [new CastPrace(c.Bitmapa, c.X, c.Y, nove)]);
        if (_prubeh is not null) _prubeh = new(_plan.Casti[0].Draha, _hodiny.Elapsed.TotalMilliseconds, Hotovo);
        Oznam(nameof(OdhadCasu));
        OznamZmenuPriPaleni();
        await HlidejPrubehAsync(klient);
    });

    /// <summary>Změna za běhu není u gravírky popsaná; když po ní přestane hlásit pohyb, práce se zastaví.</summary>
    private async Task HlidejPrubehAsync(GravirkaKlient klient)
    {
        const int krokMs = 100, limitMs = 4000;
        var (posledni, konec, ticho) = (_pocetHlaseni, _pocetHlaseni + 3, 0);
        while (ticho < limitMs)
        {
            await Task.Delay(krokMs);
            if (klient != _klient || Stav is not (StavPrace.Paleni or StavPrace.Pozastaveno) || _pocetHlaseni >= konec) return;
            if (Stav == StavPrace.Pozastaveno) continue;
            ticho = _pocetHlaseni == posledni ? ticho + krokMs : 0;
            posledni = _pocetHlaseni;
        }
        await klient.ZastavAsync();
        Chyba = T("Po změně hodnot přestala gravírka hlásit pohyb, práci jsem zastavil. Jestli laser svítí, vypni ho vypínačem!");
    }

    private void OznamZmenuPriPaleni()
    {
        Oznam(nameof(LzeMenitPriPaleni));
        Oznam(nameof(LzeMenitHodnoty));
        Oznam(nameof(TextPouzitych));
        SouhlasZmeny = false;
        Oznam(nameof(JeSilnaZmena));
        Oznam(nameof(TextSilneZmeny));
        CommandManager.InvalidateRequerySuggested();
    }

    private void VytvorZkouskuPojezdu()
    {
        if (!OverBezVrstev()) return;
        ZrusMrizku();
        _zkouskaPojezdu = true;
        _plan = ZkouskaPojezdu.Vytvor();
        NastavHotovyMotiv(_plan.Nahled, "Zkouška pojezdu");
        // Třetí čára musí začít přesně u horního kraje plochy.
        PoziceY = 0;
    }

    private void VytvorPodlozku()
    {
        if (!OverBezVrstev()) return;
        ZrusMrizku();
        NastavHotovyMotiv(Podlozka.Vytvor(), "Podložka s měřítkem");
    }

    private static int[] Cisla(string text, string nazev)
    {
        var casti = text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);
        var cisla = new List<int>();
        foreach (var c in casti)
        {
            if (!int.TryParse(c, out var i) || i is < 1 or > 100) throw new ArgumentException(F($"{nazev}: zadej čísla 1–100 oddělená čárkou."));
            cisla.Add(i);
        }
        if (cisla.Count == 0) throw new ArgumentException(F($"{nazev}: zadej aspoň jedno číslo."));
        return [.. cisla.Distinct().Order()];
    }

    /// <summary>Kliknutí do mřížky převezme hodnoty políčka.</summary>
    public void VyberPolicko(int x, int y)
    {
        if (Pracuje || _mrizka?.NaBode(x, y) is not { } p) return;
        Vyber = new Int32Rect(p.X, p.Y, p.Velikost, p.Velikost);
        Vykon = p.Vykon;
        DobaMs = p.DobaMs;
    }

    private void NactiMaterialy()
    {
        try
        {
            foreach (var m in _uloziste.Nacti()) Materialy.Add(m);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Chyba = e.Message; }
    }

    private void UlozMaterial()
    {
        var nazev = NazevMaterialu.Trim();
        if (ZakladniMaterialy.Any(m => new[] { m.Nazev, m.Zobrazeni }.Contains(nazev, StringComparer.CurrentCultureIgnoreCase)))
        {
            Chyba = F($"Název „{nazev}“ už používá základní materiál, zvol jiný.");
            return;
        }
        var novy = new Material(nazev, DobaMs, Vykon);
        ZmenVlastniMaterialy(v => [.. v.Where(m => !m.Nazev.Equals(nazev, StringComparison.CurrentCultureIgnoreCase)), novy]);
        if (!Materialy.Contains(novy)) return;
        Material = novy;
        NazevMaterialu = "";
    }

    private void SmazMaterial()
    {
        var mazany = Material;
        ZmenVlastniMaterialy(v => [.. v.Where(m => m != mazany)]);
    }

    private void ZmenVlastniMaterialy(Func<IEnumerable<Material>, Material[]> zmena)
    {
        var vlastni = zmena(Materialy.Where(m => !ZakladniMaterialy.Contains(m)));
        try
        {
            _uloziste.Uloz(vlastni);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Chyba = F($"Materiál se nepodařilo uložit: {e.Message}");
            return;
        }
        Chyba = null;
        Materialy.Clear();
        foreach (var m in ZakladniMaterialy.Concat(vlastni)) Materialy.Add(m);
    }

    private void PriPresunu()
    {
        Oznam(nameof(PopisRozmeru));
        OznamKontroly();
        Upozorneni = null;
        ObrysSedi = false;
        PosunObrys();
    }

    private void PosunObrys()
    {
        if (Obrys && !_presunObrysuCeka) _ = PresunObrysAsync();
    }

    /// <summary>Za tažením motivu posílá obrys nejvýš několikrát za sekundu.</summary>
    private async Task PresunObrysAsync()
    {
        _presunObrysuCeka = true;
        await Task.Delay(200);
        _presunObrysuCeka = false;
        if (Obrys) await Hlidej(ZapniObrysAsync);
    }

    private async Task ZapniObrysAsync()
    {
        RezimOrezu = false;
        await (Zamerovani ? _klient!.UkazBodAsync(_znacka.X, _znacka.Y)
            : _klient!.ZapniObrysAsync(PoziceX, PoziceY, Bitmapa!.Sirka, Bitmapa.Vyska));
        Obrys = _klient?.ObrysBezi == true;
    }

    private async Task VypniObrysAsync()
    {
        // Napřed příznaky, aby čekající přesun laser znovu nerozsvítil.
        Zamerovani = false;
        Obrys = false;
        try { if (_klient is { } klient) await klient.VypniObrysAsync(); }
        finally { Obrys = _klient?.ObrysBezi == true; }
    }

    private bool LzePresouvat() => MaMotiv && !PraceViditelna && !Zamerovani;

    /// <summary>Kam se zarovnává: materiál, nebo celá plocha. Motiv větší než materiál zůstane na ploše.</summary>
    private Vymera Meze
    {
        get
        {
            var plocha = new Vymera(0, 0, N, N);
            return _zamereni is { JeMaterial: true, Oblast: var o } && Bitmapa is { } b && b.Sirka <= o.Sirka && b.Vyska <= o.Vyska ? o : plocha;
        }
    }

    /// <summary>Pošle světlo na střed plochy, aby se podle něj dal položit materiál.</summary>
    private Task LaserDoprostredAsync()
    {
        if (!Zamerovani) return ZacniZamerovatAsync(N / 2, N / 2);
        NastavZnacku(N / 2, N / 2);
        return Task.CompletedTask;
    }

    private Task ZacniZamerovatAsync(int stredX, int stredY) => Hlidej(async () =>
    {
        _levyHorni = null;
        Upozorneni = null;
        _znacka = Zamereni.Znacka(stredX, stredY);
        Zamerovani = true;
        try { await ZapniObrysAsync(); }
        finally { if (!Obrys) Zamerovani = false; }
    });

    public void NastavZnacku(int x, int y)
    {
        if (!Zamerovani) return;
        _znacka = Zamereni.Znacka(x, y);
        Upozorneni = null;
        OznamZamereni();
        PosunObrys();
    }

    public void PosunZnacku(int oX, int oY) => NastavZnacku(_znacka.X + oX, _znacka.Y + oY);

    private async Task ZameritRohAsync()
    {
        if (_levyHorni is not { } roh)
        {
            _levyHorni = _znacka;
            OznamZamereni();
            return;
        }
        Zamereni zamereni;
        try { zamereni = Zamereni.ZRohu(roh, _znacka); }
        catch (ArgumentException e) { Upozorneni = e.Message; return; }
        await DokonciZamereniAsync(zamereni);
    }

    private Task DokonciZamereniAsync(Zamereni zamereni) => Hlidej(async () =>
    {
        Zamerovani = false;
        NastavZamereni(zamereni);
        UmistiMotiv();
        // Bez motivu není co objíždět; umístí se, až ho uživatel vybere.
        if (MaMotiv) await ZapniObrysAsync();
        else await VypniObrysAsync();
    });

    private void NastavZamereni(Zamereni? zamereni)
    {
        _zamereni = zamereni;
        Upozorneni = null;
        OznamZamereni();
    }

    private void OznamZamereni()
    {
        Oznam(nameof(MaZamereni));
        Oznam(nameof(Znacka));
        Oznam(nameof(ObrysMaterialu));
        Oznam(nameof(TextZnacky));
        Oznam(nameof(TextRohu));
        Oznam(nameof(TextZamereni));
    }

    private static Int32Rect NaRect(Vymera v) => new(v.X, v.Y, v.Sirka, v.Vyska);

    /// <summary>Zmenší motiv do zaměřeného materiálu a dá ho na střed.</summary>
    private void UmistiMotiv()
    {
        var puvodni = Sirka;
        if (_zamereni is { } z && _zdroj is { } o) Sirka = z.OmezSirku(Sirka, (double)o.Vyska / o.Sirka);
        Vystred();
        if (Sirka < puvodni) Upozorneni ??= T("Motiv se zmenšil, aby se na materiál vešel.");
    }

    private async Task PripravAsync()
    {
        await Hlidej(() => { Sloz(); return ZapniObrysAsync(); });
        if (!Obrys || Chyba is not null)
        {
            ZrusSlozeni();
            return;
        }
        OznamKontroly();
        Souhlas = false;
        SouhlasSilne = false;
        ObrysSedi = false;
        PotvrzeniViditelne = true;
    }

    private async Task UpravPolohuAsync()
    {
        PotvrzeniViditelne = false;
        if (_slozeni is null) return;
        ZrusSlozeni();
        // Svítil obrys všech motivů, upravovat jde jen ten rozpracovaný.
        await Hlidej(MaMotiv ? ZapniObrysAsync : VypniObrysAsync);
    }

    private void Vystred()
    {
        if (Bitmapa is not { } b) return;
        if (_zamereni is not { } z)
        {
            PoziceX = (N - b.Sirka) / 2;
            PoziceY = (N - b.Vyska) / 2;
            return;
        }
        (PoziceX, PoziceY, var presne) = z.Umisti(b.Sirka, b.Vyska);
        Upozorneni = presne ? null
            : z.JeMaterial ? T("Motiv se na zaměřený materiál nevejde.")
            : T("Motiv by přesáhl plochu gravírky, proto není přesně na středu. Zmenši ho, nebo posuň materiál.");
    }

    private Task PrepniObrysAsync() => Hlidej(async () =>
    {
        if (Obrys) await VypniObrysAsync();
        else await ZapniObrysAsync();
    });

    private Task SpustAsync() => Hlidej(async () =>
    {
        PotvrzeniViditelne = false;
        Souhlas = false;
        _prubeh = null;
        _cast = 0;
        _radek = null;
        _trvaniMs = 0;
        Vyber = null;
        Postup = 0;
        _tiskZapsan = false;
        UlozNastaveni();
        PraceViditelna = true;
        Hotovo = 0;
        await _klient!.SpustPlanAsync(_plan!, PoziceX, PoziceY);
    });

    private void UkonciPraci()
    {
        _prubeh = null;
        Hotovo = -1;
        PraceViditelna = false;
        _tiskZapsan = true;
        if (Stav == StavPrace.Dokonceno) _odRadku = 0;
        ZrusSlozeni();
        PrepoctiPlan();
        OznamOdRadku();
        OznamZmenuPriPaleni();
    }

    private void ZacniCast(int cast)
    {
        _cast = cast;
        _prubeh = null;
        Hotovo = _plan!.BoduPred(cast);
        if (cast > 0) Postup = _plan.MsPred(cast) / _plan.CelkemMs;
    }

    private void ZmenStav(StavPrace stav)
    {
        Stav = stav;
        Obrys = !Pracuje && _klient?.ObrysBezi == true;
        if (!Obrys) Zamerovani = false;
        if (stav == StavPrace.Chyba && PotvrzeniViditelne)
        {
            PotvrzeniViditelne = false;
            ZrusSlozeni();
        }
        if (stav == StavPrace.Chyba)
            Chyba = T("Spojení s gravírkou se přerušilo. Laser může dál pálit – vypni ho vypínačem na gravírce!");
        if (stav == StavPrace.Paleni && _prubeh is null)
        {
            _prubeh = new PlynulyPrubeh(_plan!.Casti[_cast].Draha, _hodiny.Elapsed.TotalMilliseconds);
            if (_cast == 0) Postup = 0;
        }
        if (stav == StavPrace.DalsiCast) Hotovo = _plan!.BoduPred(_cast + 1);
        if (stav == StavPrace.Dokonceno)
        {
            Hotovo = PocetBodu;
            Postup = 1;
        }
        PriKonciPrace(stav);
        Oznam(nameof(Pracuje));
        Oznam(nameof(LzePokracovatOdZastaveni));
        Oznam(nameof(TextNavazani));
        OznamZmenuPriPaleni();
        Oznam(nameof(LaserSviti));
        Oznam(nameof(TextPauzy));
        OznamTexty();
        CommandManager.InvalidateRequerySuggested();
    }

    private void ZpracujZpravu(ZpravaKz zprava)
    {
        switch (zprava)
        {
            case Telemetrie t:
                _teplota = t.TeplotaC;
                Oznam(nameof(TextTeploty));
                break;
            case PrubehPaleni p when Stav == StavPrace.Paleni:
                _pocetHlaseni++;
                _radek = _plan!.Casti[_cast].Y + p.Y;
                _prubeh?.Hlaseni(p.X, p.Y, _hodiny.Elapsed.TotalMilliseconds);
                break;
        }
    }

    private void OznamTexty()
    {
        Oznam(nameof(TextStavu));
        Oznam(nameof(TextUplynulo));
        Oznam(nameof(TextZbyva));
        Oznam(nameof(TextBodu));
        Oznam(nameof(TextStolku));
    }

    private async Task Hlidej(Func<Task> akce)
    {
        try
        {
            Chyba = null;
            await akce();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or ArgumentException or TimeoutException)
        {
            Chyba = e.Message;
        }
    }

    private static string Cas(double ms)
    {
        var t = TimeSpan.FromSeconds(Math.Round(ms / 1000));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{t.Minutes}:{t.Seconds:00} min";
    }
}
