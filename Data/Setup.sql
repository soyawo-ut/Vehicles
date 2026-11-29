-- Run in SQL Server Object Explorer against (localdb)\MSSQLLocalDB.
USE master;
GO
IF DB_ID(N'VehiclesWorld') IS NULL
    CREATE DATABASE VehiclesWorld;
GO
USE VehiclesWorld;
GO
IF OBJECT_ID(N'dbo.WorldInfo', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorldInfo (
        Id int NOT NULL PRIMARY KEY CHECK(Id=1),
        Version int NOT NULL,
        HasSnapshot bit NOT NULL
    );
    INSERT INTO dbo.WorldInfo VALUES (1,1,0);
END;
IF OBJECT_ID(N'dbo.Groups', N'U') IS NULL
    CREATE TABLE dbo.Groups (
        Id nvarchar(20) NOT NULL PRIMARY KEY CHECK(Id IN (N'cars',N'boats')),
        Name nvarchar(100) NOT NULL
    );
IF OBJECT_ID(N'dbo.Vehicles', N'U') IS NULL
    CREATE TABLE dbo.Vehicles (
        Id uniqueidentifier NOT NULL PRIMARY KEY,
        Type nvarchar(30) NOT NULL CHECK(Type IN (N'Car',N'Boat',N'AmphibiousCar')),
        Make nvarchar(100) NOT NULL,
        Model nvarchar(100) NOT NULL,
        Odometer float NOT NULL CHECK(Odometer >= 0),
        GroupId nvarchar(20) NOT NULL REFERENCES dbo.Groups(Id),
        SortOrder int NOT NULL UNIQUE
    );
GO
