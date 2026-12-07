# Vision

[English](README.md) | **Polski**

Telefon z Androidem jako kamerka internetowa dla komputera z Windows - z własnym tłem i efektem teleportacji.

Vision przesyła obraz z aparatu telefonu przez sieć Wi-Fi do komputera, gdzie jest widoczny jako zwykła kamera („DirectShow Softcam”) w Teams, Zoomie, Discordzie, OBS czy przeglądarce.

## Funkcje

- **Telefon jako kamerka** - obraz z przedniego lub tylnego aparatu, wybór rozdzielczości (do 1080p) i jakości obrazu.
- **Automatyczne łączenie** - telefon sam znajduje komputer w sieci lokalnej, bez wpisywania adresu IP.
- **Kamera wirtualna** - obraz trafia do każdej aplikacji obsługującej kamery DirectShow.
- **Własne tło** - zdjęcie albo pętla wideo zamiast prawdziwego tła; wycinanie osoby działa na karcie graficznej (DirectML), a bez niej na procesorze.
- **Teleportacja** - efekt znikania i pojawiania się w smudze światła (klawisz **T**).

## Wymagania

| | Minimum |
|---|---|
| Komputer | Windows 10 lub 11, 64-bit |
| Telefon | Android 6.0 lub nowszy, z aparatem |
| Sieć | telefon i komputer w tej samej sieci lokalnej (Wi-Fi lub kabel + Wi-Fi) |
| Własne tło | zalecana karta graficzna z obsługą DirectX 12 |

## Instalacja

### Komputer

1. Pobierz `Vision-Setup-<wersja>.exe` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases).
2. Uruchom instalator. Windows może pokazać ostrzeżenie SmartScreen, bo instalator nie jest podpisany certyfikatem - wybierz **Więcej informacji → Uruchom mimo to**.
3. Instalator rejestruje kamerę wirtualną i dodaje reguły zapory dla sieci **prywatnych** (porty TCP 5000 i UDP 5001).

### Telefon

1. Pobierz `Vision-<wersja>.apk` z zakładki [Releases](https://github.com/adamosmanski/Vision/releases) bezpośrednio na telefon.
2. Otwórz plik i zezwól na instalację z tego źródła, gdy Android o to poprosi.

## Użycie

1. Uruchom **Vision** na komputerze.
2. Uruchom **Vision** na telefonie i dotknij **Połącz z komputerem**. Przy pierwszym połączeniu zezwól na dostęp do aparatu.
3. W Teams, Zoomie, Discordzie lub innej aplikacji wybierz kamerę **DirectShow Softcam**.

Po stronie komputera:

- **Obróć o 90°** i **Odbij lustrzanie** zmieniają obraz wysyłany do kamery wirtualnej.
- **Tła** otwiera panel z tłami. **Dodaj tło…** kopiuje wybrane zdjęcie lub film do biblioteki (`%AppData%\Vision\Backgrounds`). Ostatnio wybrane tło jest zapamiętywane.
- **Teleportacja (T)** działa, gdy włączone jest tło.

Podgląd w oknie pokazuje dokładnie to, co widzą inni.

## Rozwiązywanie problemów

**Telefon nie znajduje komputera**
- Oba urządzenia muszą być w tej samej sieci. Sieci gości w routerach często blokują komunikację między urządzeniami.
- W Windowsie sieć musi być oznaczona jako **prywatna** (*Ustawienia → Sieć i Internet → właściwości sieci*), bo reguły zapory dotyczą tylko sieci prywatnych.
- Sprawdź, czy Vision działa na komputerze - pasek statusu pokazuje „Czekam na telefon”.

**Aplikacja nie widzi kamery „DirectShow Softcam”**
- Zamknij aplikację (np. Discorda także z zasobnika systemowego) i uruchom ją ponownie — lista kamer jest odczytywana przy starcie.
- Aplikacje 32-bitowe nie widzą 64-bitowej kamery wirtualnej.

**Obraz klatkuje**
- Użyj sieci 5 GHz albo podłącz komputer kablem do routera.
- Obniż rozdzielczość lub jakość na telefonie.
- W ustawieniach baterii telefonu wyłącz ograniczenia dla Vision.

**Obraz zamarza po wygaszeniu ekranu telefonu**
- Android zatrzymuje aparat, gdy aplikacja przechodzi w tło. Vision nie pozwala ekranowi zgasnąć samoczynnie, ale ręczne zablokowanie telefonu przerwie przesyłanie.

## Budowanie ze źródeł

Wymagane: Visual Studio 2026 z obciążeniami **Programowanie aplikacji klasycznych .NET** i **Programowanie aplikacji wieloplatformowych .NET (MAUI)** oraz zestawem Android SDK. Wersja .NET SDK jest określona w `global.json`.

```bash
git clone https://github.com/adamosmanski/Vision.git
cd Vision
dotnet build Vision.slnx
dotnet test
```

Kamera wirtualna wymaga jednorazowej rejestracji Softcama (jako administrator):

```bash
regsvr32 third_party\softcam\softcam.dll
```

### Struktura repozytorium

```
src/
  Vision.Protocol/   protokół wspólny dla telefonu i komputera (klatki, wykrywanie, porty)
  Vision.Desktop/    aplikacja Windows (WPF, MVVM): odbiór obrazu, kamera wirtualna, tła, efekty
  Vision.Mobile/     aplikacja Android (.NET MAUI, CameraX): przechwytywanie i wysyłanie obrazu
tests/               testy jednostkowe
tools/               narzędzia deweloperskie (np. Vision.TestSender: wysyła obraz testowy bez telefonu)
third_party/         biblioteki zewnętrzne dołączane do aplikacji
installer/           skrypt instalatora Windows
docs/                dokumentacja
```

### Jak to działa

```
Telefon (CameraX) → JPEG → TCP :5000 → FrameReceiver → FramePipeline → Softcam → Teams / Zoom / Discord
                                                         │
                                                         ├ FrameComposer: obrót, odbicie, kadr 1280×720
                                                         └ BackgroundCompositor: maska osoby (RVM), tło, teleportacja
```

Telefon znajduje komputer, rozsyłając zapytanie UDP na port 5001; komputer odpowiada numerem portu i swoją nazwą.

## Licencja

Vision jest udostępniany na licencji [GNU GPL v3.0](LICENSE).

Projekt korzysta z bibliotek i modeli innych autorów — szczegóły w [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
