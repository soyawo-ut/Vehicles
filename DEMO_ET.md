# Kodutöö demonstreerimine — Lecture 07 (EF Core, SOLID, DDD)

## 1. Andmebaas migratsioonidest

1. Käivita `Setup-LocalDB.cmd` (või README käsud `dotnet tool restore` ja `dotnet ef database update`).
2. Näita väljundit `dotnet ef migrations list`: `20261129153000_InitialCreate` ja
   `20261129154500_AddSnapshotSavedAt`.
3. Ava SQL Server Object Exploreris `(localdb)\MSSQLLocalDB → VehiclesUniverse`.
   Tabelid: `WorldInfo`, `Groups`, `Vehicles`, `__EFMigrationsHistory`.
4. Näita failis `Migrations/20261129153000_InitialCreate.cs` meetodeid `Up` ja `Down`
   ning teises migratsioonis `AddColumn SavedAtUtc` (olemasolev rida saab `NULL`).

## 2. EF Core režiim ja domeenireegel

1. Käivita `Run-EF.cmd`. Üleval on `DI: IWorldStorage → EfWorldStorage (EF Core)`.
2. Lisa Car (Honda / CR-V), Boat (Boat / One) ja AmphibiousCar (Amphi / One).
   Boat läheb ise Boat garage'isse, teised Car garage'isse.
3. Vali Car, sisesta kaugus 12,5 (või 12.5) ja vajuta Move.
4. Vali Car ja vajuta Change garage. Teade: „Honda CR-V cannot swim, so the Boat garage
   does not accept it.” Auto jääb oma kohale. Reeglit kaitseb `World.Transfer`, mitte ViewModel.
5. Vali AmphibiousCar ja vajuta Change garage: tema oskab ujuda, nüüd on ta Boat garage'is.
6. Märgi üles või tee ekraanipilt: ID-d, tüübid, läbisõit ja garaažid.
7. Vajuta Save world. Debug-käivituse korral näitab Visual Studio Output aken EF-i SQL-käske
   (`UPDATE WorldInfo`, `DELETE FROM Vehicles`, `INSERT`) ühes tehingus.
8. Ava tabel `Vehicles`: veerg `Type` = Car / Boat / AmphibiousCar (TPH), `GroupId` viitab tabelile `Groups`.
   `WorldInfo.SavedAtUtc` näitab salvestamise aega. Sulge rakendus.

## 3. Sama maailm ADO.NET-iga

1. Käivita `Run-ADO.cmd`. Üleval on `DI: IWorldStorage → SqlWorldStorage (ADO.NET)`.
2. Vajuta Load world. Võrdle ekraanipildiga: samad ID-d, tüübid, läbisõit ja garaažid.
   EF salvestas, ADO.NET luges: mõlemad täidavad sama `IWorldStorage` lepingut sama skeemiga.
3. Vali AmphibiousCar ja vajuta CrazyAction: odomeeter +1 km, sama garaaži Boat annab Signal-teate.
   Reaktsioonid on pärast laadimist uuesti ühendatud.
4. Vajuta Save world, sulge, käivita uuesti `Run-EF.cmd` ja Load world — EF loeb ADO.NET-i salvestuse.

## 4. Failid ja vigased andmed

1. Käivita `Run-JSON.cmd`, Load world → `world.json` (HW06 fail töötab endiselt).
2. Laadi `Data/rule-violation.json`: JSON on korrektne, aga Boat on Car garage'is.
   `World.Restore` kasutab sama reeglit, laadimine keeldub ja senine maailm jääb alles.
3. `Data/invalid-syntax.json` ja `Data/unsupported-version.json` annavad samuti vea, maailm ei muutu.
4. XML-režiimis (`Run-XML.cmd`) sama kontroll failiga `Data/invalid.xml`.

## 5. Automaatsed kontrollid

```powershell
dotnet run --project Vehicles.Checks
dotnet run --project Vehicles.Checks -- --localdb
```

Teine käsk loob ajutise LocalDB andmebaasi migratsioonidest, salvestab EF-iga ja loeb
ADO.NET-iga (ja vastupidi) ning kustutab andmebaasi.

## Lühike selgitus õpetajale

„Jätkasin Vehicles-projekti. Salvestusleping on nüüd `IWorldStorage`: `SaveAsync(World)` ja
`LoadAsync()`. Sellel on neli teostust: JSON, XML, ADO.NET ja EF Core. Käivitamisel valib DI
`--storage` argumendi järgi EF või ADO.NET teostuse; ViewModel teab ainult lepingut.

EF-is valisin päriluse jaoks TPH: Car, Boat ja AmphibiousCar erinevad käitumise, mitte
andmete poolest, seega piisab ühest Vehicles tabelist, kus `Type` on discriminator.
TPT annaks tühjad tabelid ja JOIN-id, TPC kopeeriks ühised veerud kolme tabelisse.
Garaaži kuuluvus `GroupId` ja järjekord `SortOrder` on shadow-omadused: domeeniklassis neid välju pole.
Skeemi loovad kaks migratsiooni, sama skeemi kasutab ka ADO.NET.

Salvestamine on üks tehing: metaandmed, garaažid ja kõik sõidukid koos. Laadimisel loob EF
õiged tüübid, `World.Restore` paneb sõidukid domeenireeglite kaudu õigetesse hoidlatesse
(`Repository<T>`) ja ühendab CrazyAction-reaktsioonid uuesti.

SOLID: enne andis leping ka andmebaasile failitee ja ViewModel kontrollis `if (Mode == "LocalDB")`.
Nüüd teeb faili valiku adapter `FileWorldStorage`; EF-i lisamiseks ei pidanud ViewModelit muutma.

DDD: entiteet on `Vehicle` (identiteet on `Id`), väärtusobjekt on `VehicleName(Make, Model)`,
agregaat on `World` koos kahe garaažiga. Reegel: Car garage'is on ainult sõitvad ja Boat garage'is
ainult ujuvad sõidukid. Seda kaitsevad `World.Add` ja `World.Transfer`, seega kehtib reegel nii
nupu, faili kui ka andmebaasi laadimise korral. ViewModel ei sisalda SQL-i, EF-i seadistust ega
domeenireegli koopiat.”
