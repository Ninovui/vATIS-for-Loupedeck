# vATIS pour Loupedeck

Adaptation en C# (Logi Actions SDK) de
[streamdeck-vatis](https://github.com/neilenns/streamdeck-vatis) de Neil Enns, licence MIT.
Les images sont propres à ce plugin.

Nécessite vATIS 4.1.0-beta.7 ou plus récent et Logi Plugin Service 6.4 ou plus récent (Windows).

## Rien à régler

Neuf actions à glisser telles quelles : ni nom, ni formulaire, ni dossier.

| Action | Affichage | Appui court | Appui long |
| --- | --- | --- | --- |
| vATIS status | Rouge CLOSED : vATIS fermé. Rouge DISC : aucun ATIS en ligne. Vert : ton ATIS. Gris-bleu OBS : observés seulement | - | Rafraîchit tout |
| ATIS 1 à 8 | Terrain, lettre, QNH | Acquitte (vATIS s'arrête de clignoter aussi) | Acquitte tous les ATIS |

Bleu : connecté par toi. Gris-bleu : observé. Jaune et orange clignotants : nouvel ATIS. Noir OFF :
hors ligne.

**ATIS 1 est toujours le terrain contrôlé**, même si son ATIS est hors ligne. Les autres ATIS en ligne
suivent : ceux connectés depuis ce vATIS, puis ceux observés. vATIS ne connaît pas ta position, elle
est lue dans vacs (Remote Control activé), sinon dans TrackAudio. Si aucun des deux ne la donne, ou si
le terrain n'est pas dans le profil vATIS (LFMM_CTR par exemple), l'ATIS 1 est le premier connecté.

## Compiler et vérifier

    powershell -ExecutionPolicy Bypass -File build.ps1
    cd tests
    dotnet run
