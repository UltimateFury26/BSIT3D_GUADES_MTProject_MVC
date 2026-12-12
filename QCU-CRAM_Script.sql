/* =====================================================================
   QCU-CRAM_DB - COMPLETE DATABASE SETUP (ONE SCRIPT)
   QCU-CRAM: Collaboration Room Access and Monitoring (ASP.NET MVC 5 + EF6 + MS SQL)

   HOW TO USE
     Open this file in SSMS, connect to your SQL Server and press F5 (Execute).
     It creates the database [QCU-CRAM_DB] if it is missing, then the nine tables and the
     starting data (6 rooms, 9 time slots, 5 settings). Safe to run again: tables are created
     only if missing and every insert is guarded, so nothing is duplicated or overwritten.

   LOGIN
     The admin account is NOT in this script. The website creates it the first time it starts:
     Username: admin      Password: admin123      (change it after the first sign-in)
   ===================================================================== */

IF DB_ID('QCU-CRAM_DB') IS NULL CREATE DATABASE [QCU-CRAM_DB];
GO
USE [QCU-CRAM_DB];
GO
SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;   -- required by the filtered index below
GO

/* ---------- Tables ---------- */
IF OBJECT_ID('dbo.Rooms', 'U') IS NULL
CREATE TABLE dbo.Rooms (
    RoomID      INT IDENTITY(1,1) PRIMARY KEY,
    RoomName    NVARCHAR(50) NOT NULL UNIQUE,
    MinCapacity INT NOT NULL DEFAULT 5,
    MaxCapacity INT NOT NULL DEFAULT 10,
    IsActive    BIT NOT NULL DEFAULT 1,
    CONSTRAINT CK_Rooms_Capacity CHECK (MinCapacity > 0 AND MaxCapacity >= MinCapacity)
);

IF OBJECT_ID('dbo.TimeSlots', 'U') IS NULL
CREATE TABLE dbo.TimeSlots (
    TimeSlotID INT IDENTITY(1,1) PRIMARY KEY,
    StartTime  TIME(0) NOT NULL UNIQUE,
    EndTime    TIME(0) NOT NULL,
    IsActive   BIT NOT NULL DEFAULT 1,
    CONSTRAINT CK_TimeSlots_Range CHECK (EndTime > StartTime)
);

IF OBJECT_ID('dbo.Students', 'U') IS NULL
CREATE TABLE dbo.Students (
    StudentID           INT IDENTITY(1,1) PRIMARY KEY,
    StudentNumber       NVARCHAR(20)  NOT NULL UNIQUE,
    LastName            NVARCHAR(60)  NOT NULL,
    FirstName           NVARCHAR(60)  NOT NULL,
    MI                  NVARCHAR(5)   NULL,
    Email               NVARCHAR(120) NOT NULL UNIQUE,
    Program             NVARCHAR(100) NOT NULL,
    RequesterType       NVARCHAR(20)  NOT NULL,
    PasswordHash        NVARCHAR(200) NOT NULL,
    NoShowCount         INT NOT NULL DEFAULT 0,
    IsRestricted        BIT NOT NULL DEFAULT 0,
    RestrictionLiftDate DATETIME NULL,
    CreatedAt           DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT CK_Students_Type CHECK (RequesterType IN ('Student','Faculty','Visitor'))
);

IF OBJECT_ID('dbo.AdminUsers', 'U') IS NULL
CREATE TABLE dbo.AdminUsers (
    AdminID      INT IDENTITY(1,1) PRIMARY KEY,
    Username     NVARCHAR(50)  NOT NULL UNIQUE,
    PasswordHash NVARCHAR(200) NOT NULL,
    FullName     NVARCHAR(120) NOT NULL,
    IsActive     BIT NOT NULL DEFAULT 1
);

IF OBJECT_ID('dbo.Reservations', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Reservations (
        ReservationID   INT IDENTITY(1,1) PRIMARY KEY,
        StudentID       INT NOT NULL FOREIGN KEY REFERENCES dbo.Students(StudentID),
        RoomID          INT NOT NULL FOREIGN KEY REFERENCES dbo.Rooms(RoomID),
        TimeSlotID      INT NOT NULL FOREIGN KEY REFERENCES dbo.TimeSlots(TimeSlotID),
        ReservationDate DATE NOT NULL,
        Purpose         NVARCHAR(300) NOT NULL,
        NumberOfMembers INT NOT NULL,
        Status          NVARCHAR(20) NOT NULL DEFAULT 'Pending',
        CreatedAt       DATETIME NOT NULL DEFAULT GETDATE(),
        CheckedInAt     DATETIME NULL,
        CONSTRAINT CK_Res_Status  CHECK (Status IN ('Pending','Approved','Reassigned','Declined','Cancelled','CheckedIn','Completed','Forfeited')),
        CONSTRAINT CK_Res_Members CHECK (NumberOfMembers BETWEEN 5 AND 10)
    );
    -- Safety net against double-booking: only ONE active reservation per room / date / slot
    CREATE UNIQUE INDEX UX_Res_ActiveSlot ON dbo.Reservations (RoomID, ReservationDate, TimeSlotID)
        WHERE Status <> 'Declined' AND Status <> 'Cancelled' AND Status <> 'Forfeited';
    CREATE INDEX IX_Res_Date    ON dbo.Reservations (ReservationDate);
    CREATE INDEX IX_Res_Student ON dbo.Reservations (StudentID);
END

IF OBJECT_ID('dbo.ReservationMembers', 'U') IS NULL
CREATE TABLE dbo.ReservationMembers (
    MemberID      INT IDENTITY(1,1) PRIMARY KEY,
    ReservationID INT NOT NULL FOREIGN KEY REFERENCES dbo.Reservations(ReservationID) ON DELETE CASCADE,
    LastName      NVARCHAR(60) NOT NULL,
    FirstName     NVARCHAR(60) NOT NULL,
    MI            NVARCHAR(5)  NULL
);

IF OBJECT_ID('dbo.ReservationStatusHistory', 'U') IS NULL
CREATE TABLE dbo.ReservationStatusHistory (
    HistoryID     INT IDENTITY(1,1) PRIMARY KEY,
    ReservationID INT NOT NULL FOREIGN KEY REFERENCES dbo.Reservations(ReservationID) ON DELETE CASCADE,
    OldStatus     NVARCHAR(20) NULL,
    NewStatus     NVARCHAR(20) NOT NULL,
    ChangedByRole NVARCHAR(10) NOT NULL,
    ChangedBy     INT NULL,
    ChangedAt     DATETIME NOT NULL DEFAULT GETDATE(),
    Notes         NVARCHAR(300) NULL,
    CONSTRAINT CK_Hist_Role CHECK (ChangedByRole IN ('Admin','Student','System'))
);

IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
CREATE TABLE dbo.Notifications (
    NotificationID INT IDENTITY(1,1) PRIMARY KEY,
    StudentID      INT NOT NULL FOREIGN KEY REFERENCES dbo.Students(StudentID),
    ReservationID  INT NULL FOREIGN KEY REFERENCES dbo.Reservations(ReservationID) ON DELETE SET NULL,
    Message        NVARCHAR(400) NOT NULL,
    IsRead         BIT NOT NULL DEFAULT 0,
    CreatedAt      DATETIME NOT NULL DEFAULT GETDATE()
);

IF OBJECT_ID('dbo.Settings', 'U') IS NULL
CREATE TABLE dbo.Settings (
    SettingKey   NVARCHAR(50)  PRIMARY KEY,
    SettingValue NVARCHAR(100) NOT NULL,
    Description  NVARCHAR(200) NULL
);
GO

/* ---------- Starting data ---------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Rooms)
    INSERT INTO dbo.Rooms (RoomName, MinCapacity, MaxCapacity, IsActive) VALUES
     ('Collab Room 1', 5, 10, 1), ('Collab Room 2', 5, 10, 1), ('Collab Room 3', 5, 10, 1),
     ('Collab Room 4', 5, 10, 1), ('Collab Room 5', 5, 10, 1), ('Collab Room 6', 5, 10, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.TimeSlots)
    INSERT INTO dbo.TimeSlots (StartTime, EndTime, IsActive) VALUES
     ('08:00','09:00',1), ('09:00','10:00',1), ('10:00','11:00',1), ('11:00','12:00',1), ('12:00','13:00',1),
     ('13:00','14:00',1), ('14:00','15:00',1), ('15:00','16:00',1), ('16:00','17:00',1);

-- One key at a time, so a value changed by hand is never overwritten.
INSERT INTO dbo.Settings (SettingKey, SettingValue, Description)
SELECT v.k, v.val, v.d
FROM (VALUES
    ('GraceMinutes',         '15', 'Minutes after slot start before an unclaimed booking is forfeited'),
    ('NoShowThreshold',      '3',  'Forfeitures before a student is restricted'),
    ('RestrictionDays',      '7',  'Days a restriction lasts'),
    ('AdvanceBookingDays',   '1',  'Booking must be exactly this many days ahead'),
    ('DevTimeOffsetMinutes', '0',  'TESTING ONLY: shifts system clock by this many minutes')
) AS v(k, val, d)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Settings s WHERE s.SettingKey = v.k);
GO

PRINT 'QCU-CRAM_DB is ready. Start the website; it creates the admin account on first run.';
GO
