# Cosa non ha funzionato

Provato, misurato, tolto. Prima di riprovarci, chiediti cosa è cambiato da allora.

| Idea | Cosa è successo |
|---|---|
| Togliere il rumore prima dell'ascolto | Nessun guadagno |
| Separare la voce dalla musica con una rete apposta | Nessun guadagno nel primo ascolto |
| Far riascoltare a Parakeet i punti in disaccordo con il suono un po' cambiato | Utile sulla prova piccola, niente su una più grande: 1.170 parole sbagliate senza, 1.186 con |
| Un piccolo modello linguistico come giudice | Circa 30 parole giuste in più su 7.390, per un gigabyte e due secondi e mezzo a dubbio. Vedi [la decisione](../Decisioni/Nessun-giudice.md) |
| Il filtro della voce dentro Whisper | Tagliava le prime lettere e incollava scene lontane. Ora le voci le cerca Scribe |
| Prendere intero uno degli ascolti di una battuta | Si perdeva quello che gli altri avevano capito bene. Ora si confrontano parola per parola |

## Recuperare le parole che nessuno dei due sente

Prova del 27 dicembre 2026: quattro scene, 2.790 parole, 52 perse da **tutti e due** i motori. Riascoltando con il suono cambiato, quante tornano?

| Come | Parole ritrovate su 52 |
|---|---|
| Solo le frequenze della voce | 4 |
| Come al telefono | 9 |
| Rumore tolto da una rete | 6 |
| Taglio spostato di poco | 6 |
| Voce separata dalla musica | 12 |

Insieme a queste arrivano anche parole **sbagliate**, e la regola «se due ascolti concordano, tienila» non basta a distinguerle. Per questo non è entrata in Scribe. La prova si rifà con `.github/scripts/scribe-before.py`, modo `second`.
