# vATIS for Loupedeck

🇫🇷 [Français](#français) · 🇬🇧 [English](#english)

![Boutons / Buttons](docs/preview.png)

---

## Français

Affiche la lettre ATIS et le QNH de [vATIS](https://vatis.app) sur un Loupedeck. Adaptation en C# de
[streamdeck-vatis](https://github.com/neilenns/streamdeck-vatis) de Neil Enns (licence MIT). Les images
sont propres à ce plugin. Projet communautaire, sans lien avec vATIS, VATSIM ni Logitech.

### Prérequis

- Windows et Logi Plugin Service 6.4 ou plus récent
- vATIS 4.1.0-beta.7 ou plus récent

### Installation

1. Télécharge le fichier `.lplug4` dans les [Releases](../../releases).
2. Double-clique dessus.
3. Dans Loupedeck, affiche le plugin **vATIS** et glisse ses actions sur tes touches. Rien à régler.

### Les boutons

| Action | Affichage | Appui court | Appui long |
| --- | --- | --- | --- |
| **vATIS status** | L'état de vATIS | - | Recharge tous les ATIS |
| **ATIS 1 (terrain contrôlé)** | Terrain, lettre, QNH de ton terrain | Acquitte le nouvel ATIS | Acquitte tous les ATIS |
| **ATIS 2 à 8** | Terrain, lettre, QNH des autres ATIS en ligne | Acquitte le nouvel ATIS | Acquitte tous les ATIS |

Acquitter arrête aussi le clignotement dans vATIS.

### Les couleurs

| Bouton | Couleur | Signification |
| --- | --- | --- |
| Statut | Rouge, CLOSED | vATIS est fermé |
| Statut | Rouge, DISC | vATIS est ouvert, mais aucun ATIS n'est en ligne |
| Statut | Vert | Ton ATIS est connecté (son terrain, ou leur nombre) |
| Statut | Gris-bleu, OBS | Seulement des ATIS observés |
| ATIS | Bleu | Connecté par toi |
| ATIS | Gris-bleu | Observé |
| ATIS | Jaune et orange, clignotant | Nouvel ATIS à acquitter |
| ATIS | Noir, OFF | Hors ligne |

### L'ordre des ATIS

- **L'ATIS 1 est toujours ton terrain**, même si son ATIS est hors ligne.
- Viennent ensuite les ATIS en ligne : ceux que tu as connectés, puis ceux que tu observes.
- vATIS ne connaît pas ta position. Elle est lue dans vacs (Remote Control activé), sinon dans TrackAudio.
- Sans position, ou si ton terrain n'est pas dans ton profil vATIS (`LFMM_CTR` par exemple), l'ATIS 1 est
  le premier ATIS connecté.

### En cas de problème

- **CLOSED alors que vATIS est ouvert** : vérifie sa version, puis fais un appui long sur le statut.
- **L'ATIS 1 n'est pas ton terrain** : vérifie que vacs ou TrackAudio est connecté.

---

## English

Shows the ATIS letter and the QNH from [vATIS](https://vatis.app) on a Loupedeck. C# adaptation of
[streamdeck-vatis](https://github.com/neilenns/streamdeck-vatis) by Neil Enns (MIT license). The images
belong to this plugin. Community project, not affiliated with vATIS, VATSIM or Logitech.

### Requirements

- Windows and Logi Plugin Service 6.4 or later
- vATIS 4.1.0-beta.7 or later

### Installation

1. Download the `.lplug4` file from the [Releases](../../releases).
2. Double-click it.
3. In Loupedeck, show the **vATIS** plugin and drag its actions onto your keys. Nothing to set.

### Buttons

| Action | Shows | Short press | Long press |
| --- | --- | --- | --- |
| **vATIS status** | The state of vATIS | - | Reloads every ATIS |
| **ATIS 1 (terrain contrôlé)** | Airport, letter and QNH of your airport | Acknowledges the new ATIS | Acknowledges every ATIS |
| **ATIS 2 to 8** | Airport, letter and QNH of the other ATIS online | Acknowledges the new ATIS | Acknowledges every ATIS |

Acknowledging also stops the blinking in vATIS.

### Colors

| Button | Color | Meaning |
| --- | --- | --- |
| Status | Red, CLOSED | vATIS is closed |
| Status | Red, DISC | vATIS is open, but no ATIS is online |
| Status | Green | Your ATIS is connected (its airport, or how many) |
| Status | Gray-blue, OBS | Only observed ATIS |
| ATIS | Blue | Connected by you |
| ATIS | Gray-blue | Observed |
| ATIS | Yellow and orange, blinking | New ATIS to acknowledge |
| ATIS | Black, OFF | Offline |

### Order of the ATIS

- **ATIS 1 is always your airport**, even when its ATIS is offline.
- The ATIS online come next: the ones you connected, then the ones you observe.
- vATIS doesn't know your position. It is read from vacs (with Remote Control on), or else from TrackAudio.
- Without a position, or when your airport isn't in your vATIS profile (`LFMM_CTR` for instance), ATIS 1
  is the first connected ATIS.

### Troubleshooting

- **CLOSED while vATIS is open**: check its version, then long press the status.
- **ATIS 1 isn't your airport**: check that vacs or TrackAudio is connected.
