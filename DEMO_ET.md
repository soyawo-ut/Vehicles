# Kodutöö demonstreerimine — Lecture 06

## 1. Sama maailma salvestamine kolme kohta

1. Käivita `Data/Setup.sql` LocalDB-s vastavalt README juhendile.
2. Käivita `Run-LocalDB.cmd`. Näita ülal teksti:
   `DI: IWorldStorage → SqlWorldStorage (LocalDB)`.
3. Lisa Car (Honda / CR-V), Boat (Boat / One) ja AmphibiousCar (Amphi / One).
4. Vali Car, sisesta kaugus 12,5 (või 12.5 vastavalt Windowsi piirkonnasättele), vajuta Move.
5. Vali AmphibiousCar, vajuta Move ning Change garage. Nüüd on ta Boat garage'is.
6. Märgi üles või tee ekraanipilt: ID-d, tüübid, läbisõit ja rühmad.
7. Vajuta Export JSON → `world.json`, Export XML → `world.xml`, Save world → LocalDB.
   Ära muuda maailma nende kolme salvestuse vahel.
8. Sulge rakendus.

## 2. JSON taastamine ja reaktsioonid

1. Käivita Run-JSON.cmd. Näita DI registreerimise tulemust akna ülaosas.
2. Load world → world.json. Võrdle ID-sid, tüüpe, läbisõitu ja rühmi ekraanipildiga.
3. Vali AmphibiousCar ja vajuta CrazyAction.
4. Tema odomeeter suureneb 1 km võrra ning UI uueneb.
   Sama garaaži Boat annab Signal-teate. Car teises garaažis ei reageeri.
5. Vajuta Change garage ning uuesti CrazyAction: nüüd reageerib Car tuledega.
6. Need muudatused jäta salvestamata, et säiliks algne võrdlusfail.

## 3. XML taastamine

1. Sulge rakendus ning käivita Run-XML.cmd.
2. Load world → world.xml. Võrdle sama algse ekraanipildiga.
3. Näita, et AmphibiousCar tüüp ja paigutus on säilinud ning CrazyAction töötab.
4. Sulge salvestamata.

## 4. Vigane või sobimatu fail

1. Käivita JSON-režiim, laadi world.json.
2. Proovi laadida `Data/invalid-syntax.json`: parser annab vea.
3. Kontrolli, et olemasolevad ID-d, läbisõit ja rühmad ei muutunud.
4. Proovi `Data/unsupported-version.json`: JSON on süntaktiliselt korrektne,
   kuid versioon ei sobi. Maailm jääb jälle alles.
5. XML-režiimis korda kontrolli failiga `Data/invalid.xml`.
6. Vajuta olemasoleva sõiduki CrazyAction — vana maailm on endiselt kasutatav.

## 5. LocalDB taastamine

1. Sulge rakendus, käivita Run-LocalDB.cmd ja vajuta Load world.
2. Võrdle algse ekraanipildiga: samad ID-d, tüübid, väljad ja rühmad.
3. Käivita CrazyAction ning näita reaktsiooni ja odomeetri muutumist.
4. Ava SQL Server Object Exploreris VehiclesWorld tabelid.
   Vehicles.GroupId viitab Groups.Id-le. Save kasutab parameetreid ja üht tehingut.

## Lühike selgitus õpetajale

„Jätkasin Vehicles-projekti. Eraldasin loogika MainViewModeli ja lisasin
Repository<T> hoidlad. WorldDto hoiab ainult salvestatavaid andmeid.
JSON-, XML- ja LocalDB-teostus kasutavad sama IWorldStorage liidest.
App valib teostuse käivitamisel ja annab selle ViewModelile konstruktoriga.
Laadimisel kontrollin DTO-d, loon õiged sõidukitüübid ja ühendan sündmused uuesti.
Alles siis asendan vana maailma. Vigase faili korral senine maailm ei muutu.
LocalDB-s salvestan sõidukid ja rühmad parameetritega SQL-käskudega ühe tehinguna.”
