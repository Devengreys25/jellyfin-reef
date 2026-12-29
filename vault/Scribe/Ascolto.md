# L'ascolto

## 1. L'audio

- Si legge **una volta sola** con ffmpeg.
- **5.1 e 7.1:** si ascolta la cassa centrale, dove stanno i dialoghi. **Stereo:** un filtro di ffmpeg tira fuori quello che i due lati hanno in comune. Se al centro non c'è niente, si torna al mix intero. (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/AudioFocus.cs`)
- Con due tracce nella lingua giusta vince la 5.1. Le tracce per non vedenti sono escluse.
- Sigle e titoli di coda che Jellyfin conosce vengono silenziati.

## 2. Le voci

Scribe cerca le voci **da solo**, prima di Whisper (`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/FilmVoices.cs`), e gli dà tratti interi di film tagliati nelle pause (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/VoiceWindows.cs`). Il filtro della voce **dentro** Whisper è spento: tagliava troppo stretto e incollava scene lontane tra loro.

## 3. Il volume

Whisper misura mezzo minuto sul suo momento più forte, quindi un sussurro accanto a un urlo sparisce. Prima dell'ascolto le voci vengono portate a un livello simile (`Level` in `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/WavAudio.cs`). Solo nel primo ascolto: una battuta riascoltata è da sola, e non ci guadagna niente.

## 4. Whisper

`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/WhisperCppEngine.cs`. A ogni finestra vanno i nomi del film e le ultime parole del pezzo prima, così lo stile resta lo stesso. Quelle parole si passano solo se sono scritte bene: un testo senza punteggiatura insegnerebbe il difetto al pezzo dopo.

Con almeno 16 processori lavorano due pezzi insieme. Se qualcuno sta guardando con transcodifica, si usa metà dei processori.

## 5. Il secondo motore, se scelto

Parakeet ascolta le stesse finestre. Poi `plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/TwoEars.cs` mette i due testi uno accanto all'altro:

- **dove sono uguali**, resta così;
- **dove sono diversi**, vince la versione più credibile. Contano quanto il motore era sicuro, se le parole esistono e se di solito stanno insieme.

Le parole che stanno insieme vengono da una tabella di soli conteggi, ricavata dai sottotitoli dei film (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Phrases.cs`, `.github/workflows/phrases.yml`).

I numeri in cima a `TwoEars.cs` non sono a occhio: vengono da 640 punti di un film letti uno per uno e da un'ora e mezza di parlato con il testo noto. **Prima di toccarli, rimisura**: [Le misure](../Misure/Misure-di-Scribe.md).

## Altri motori

Un server Whisper o un servizio compatibile con OpenAI (`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/HttpEngines.cs`) fanno solo il primo ascolto: silenzi, dubbi e tempi precisi hanno bisogno di whisper.cpp.
