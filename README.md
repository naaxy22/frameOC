# frameOC

Windows 10/11 gaming settings in one place, each explained, each reversible. In 8 languages.

*[Italiano sotto](#italiano)*

## What it does
- Changes Windows settings for games, latency, network, privacy and interface. You choose each one and confirm before anything changes.
- Saves the previous values and puts them back from the Restore page.
- Graphics presets for Fortnite, and guides for Valorant, NVIDIA, AMD and BIOS.
- Before and after benchmarks for FPS and network.

Results depend on the PC. The estimates in the program are only estimates.

## Install and remove
1. Download `frameOC.zip` from Releases and extract the whole folder.
2. Run `frameOC.exe`. It asks for administrator rights because it changes Windows settings.
3. To remove it: open **Restore**, restore everything, then delete the folder and `%LocalAppData%\frameOC`.

Requires Windows 10 or 11 and .NET Framework 4.8.

## Safety
The program changes the registry, power plans, scheduled tasks and network card settings. Removed Store apps and maintenance tools are not covered by Restore. Create a restore point first.

Verify a download with `gh attestation verify frameOC.zip --repo OWNER/REPO`, or compare it with `SHA256.txt`.

If an antivirus reports it, please open an issue with the detection name. Do not turn off your antivirus.

## Build
```
dotnet build src/frameOC.csproj -c Release
```

[Privacy](PRIVACY.md) | [Code signing policy](CODE_SIGNING_POLICY.md) | [MIT license](LICENSE) | [Third-party licenses](src/LICENZE.txt)

Not affiliated with Microsoft, Epic Games, Riot Games, NVIDIA, AMD or Intel.

## Italiano
Impostazioni di Windows per i giochi in un unico programma: ognuna spiegata e annullabile.

1. Scarica `frameOC.zip` da Releases ed estrai tutta la cartella.
2. Apri `frameOC.exe`. Chiede i permessi di amministratore perché cambia impostazioni di Windows.
3. Per rimuoverlo: apri **Ripristino**, ripristina tutto, poi elimina la cartella e `%LocalAppData%\frameOC`.

Le app rimosse e gli strumenti di Manutenzione non si annullano da Ripristino. Crea prima un punto di ripristino.
