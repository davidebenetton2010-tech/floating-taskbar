# Floating Taskbar

Un pannello di vetro sfocato per il desktop di Windows 11, fatto con [Rainmeter](https://www.rainmeter.net/): una griglia di icone per aprire al volo programmi, giochi, cartelle o siti.

- Vetro sfocato vero (anche sopra sfondi animati come Lively), simile al menu Start
- Solo icone, allineate a distanza uguale, che si ingrandiscono con un'animazione al passaggio del mouse
- Colonne, dimensione delle icone, tinta e opacità regolabili
- Icone estratte automaticamente dai collegamenti, in alta risoluzione
- Trascina un'icona, un programma o una cartella sul pannello per aggiungerla; tasto destro → **Elimina** per toglierla
- Fino a 24 caselle; il vetro si adatta alle righe usate

## Requisiti

- Windows 11 con gli "Effetti di trasparenza" attivi
- [Rainmeter](https://www.rainmeter.net/) 4.5 o successivo
- [.NET 10 SDK](https://dotnet.microsoft.com/download) per compilare `VetroGlass.exe` (il programma che disegna il vetro)

## Installazione

1. Clona o scarica la repo dentro la cartella delle skin di Rainmeter (di solito `Documenti\Rainmeter\Skins`):
   ```powershell
   cd "$env:USERPROFILE\Documents\Rainmeter\Skins"
   git clone https://github.com/davidebenetton2010-tech/floating-taskbar.git
   ```
2. Compila il programma del vetro (crea `VetroGlass.exe` nella cartella della skin):
   ```powershell
   cd floating-taskbar
   dotnet publish VetroGlass -c Release -o .
   ```
3. Genera le icone dei collegamenti di esempio:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Icone.ps1
   ```
4. In Rainmeter: **Aggiorna tutto**, poi carica `floating-taskbar\Vetro.ini`.

## Uso

**Aggiungere:** trascina sul pannello un collegamento (es. dal desktop), un programma, un file o una cartella; mentre trascini compare un leggero velo bianco. I collegamenti `.lnk`/`.url` vengono copiati nella sottocartella `Collegamenti` della skin, così continuano a funzionare anche se elimini l'originale; per programmi, file e cartelle viene creato lì un collegamento. Il nuovo elemento prende la prima casella libera.

**Togliere:** tasto destro su un'icona → **Elimina**. Le caselle successive scalano per non lasciare buchi; il collegamento copiato nella cartella della skin viene cancellato, gli originali non vengono toccati.

Tasto destro sulle zone vuote del pannello:

| Voce | Cosa fa |
|---|---|
| Modifica collegamenti | Apre `Collegamenti.inc` nel Blocco note; quando lo chiudi rigenera le icone e ricarica la skin |
| Più colonne / Meno colonne | Cambia quante icone per riga |
| Icone più grandi / più piccole | Ridimensiona tutto in proporzione |

In `Collegamenti.inc` ogni casella ha due righe: `NomeN` (un nome per ricordarti cos'è) e `LinkN` (programma, collegamento `.lnk`/`.url`, cartella, file o sito). Fino a 24 caselle; lascia `NomeN` vuoto per nasconderne una. `Usate` la aggiorna da solo `Icone.ps1`. Nei percorsi puoi usare `#CURRENTPATH#` per indicare la cartella della skin, utile per tenere i collegamenti in una sottocartella (es. `#CURRENTPATH#Giochi\Gioco.url`).

In `Vetro.ini`, sezione `[Variables]`:

- `Tinta` – colore del velo sopra il vetro, `AARRGGBB` (es. `15000000` velo scuro leggero, `10EEEEEE` velo chiaro, `00000000` nessuno)
- `Opacita` – quanto copre il vetro sfocato, da `0` (sfondo nitido) a `100` (tutto sfocato)
- `Colonne`, `Cella` – disposizione e dimensione (l'icona è 4/7 della casella)
- `Zoom` – ingrandimento al passaggio del mouse (es. `1.2` = +20%)
- `Passi`, `Intervallo` – animazione dello zoom: numero di passaggi e millisecondi tra uno e l'altro

Dopo una modifica: tasto destro → **Aggiorna skin**.

## Come funziona

Le skin di Rainmeter sono finestre *layered* e Windows non concede loro lo sfondo sfocato moderno (quello di menu Start e Acrylic): il vecchio effetto `ACCENT_ENABLE_ACRYLICBLURBEHIND` su Windows 11 25H2 produce solo un velo quasi opaco.

Per questo `VetroGlass.exe` crea una finestra separata, senza bordi e non attivabile, che:

1. usa `Compositor.CreateHostBackdropBrush()` (Windows.UI.Composition) con `DWMWA_USE_HOSTBACKDROPBRUSH`: lo stesso sfondo sfocato da cui parte il vetro del menu Start;
2. ci mette sopra la tinta e regola l'opacità;
3. resta incollata sotto la skin, seguendone posizione, dimensione e visibilità, con gli angoli arrotondati di Windows 11;
4. si chiude da sola quando la skin viene scaricata o Rainmeter si chiude.

Rainmeter non accetta file trascinati sulle skin: mentre trascini qualcosa da fuori sopra il pannello, `VetroGlass.exe` mostra sopra di esso una finestra quasi trasparente che riceve il rilascio (`VetroGlass/Rilascio.cs`). Per il tasto destro, la skin scrive il numero della casella in `Comando.ini` e il programma mostra il menu **Elimina**.

`Icone.ps1` estrae le icone con `IShellItemImageFactory`, le stesse che mostra Esplora file, a 96×96 e senza la freccia dei collegamenti.

## Limiti

- La quantità di sfocatura la decide Windows; `Opacita` la attenua mescolandola con lo sfondo nitido.
- Spostando il pannello il vetro lo insegue con un minimo ritardo.
- Testato solo con la skin in posizione "Normale".

## Licenza

[MIT](LICENSE)
