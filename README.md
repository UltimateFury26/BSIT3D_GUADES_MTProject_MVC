# QCU-CRAM: Collaboration Room Access and Monitoring

**Student:** Guades (BSIT 3D)  
**Stack:** ASP.NET MVC 5 (.NET Framework 4.8) · Entity Framework 6 · Microsoft SQL Server

A room reservation system for the Quezon City University library. Students and faculty book collaboration
rooms by date and time slot; the library assistant (admin) approves, checks in and monitors bookings, manages
rooms, time slots and restrictions, and prints reports.

---

## 1. What you need on your computer

| Requirement | Notes |
|---|---|
| Windows 10 / 11 | The project is .NET Framework, so it runs on Windows only. |
| **Visual Studio 2022** | Install the **"ASP.NET and web development"** workload. |
| **.NET Framework 4.8** | Included with the workload above (or install the 4.8 Developer Pack). |
| **SQL Server Express** (or any SQL Server) | Free: <https://www.microsoft.com/sql-server/sql-server-downloads> |
| **SQL Server Management Studio (SSMS)** | Used to run the database script. Free download from Microsoft. |
| Internet connection (first run only) | Visual Studio restores the NuGet packages automatically. |

---

## 2. Set up the database (about 1 minute)

The website reads everything from a database named **`QCU-CRAM_DB`**. One script creates it and fills it for you.

1. Open **SSMS** and connect to your SQL Server (for SQL Server Express this is usually `localhost\SQLEXPRESS`, using **Windows Authentication**).
2. In the main project folder (the one that contains this README and the `.slnx` file), open **`QCU-CRAM_Script.sql`** (File → Open → File).
3. Press **F5** / **Execute** and wait until it finishes with no red errors. That is the whole database setup.

The script creates the database, the nine tables, 6 rooms, 9 time slots (08:00 to 17:00) and the default settings.
It is safe to run again; it will not duplicate data.

<details>
<summary>Prefer the command line instead of SSMS?</summary>

Open **PowerShell** in the main project folder (next to this README) and run:

```powershell
sqlcmd -S "localhost\SQLEXPRESS" -E -b -i QCU-CRAM_Script.sql
```
</details>

---

## 3. Point the website at your SQL Server (only if needed)

The project is set to use `localhost\SQLEXPRESS` with Windows Authentication. If your SQL Server has a
different name, open `BSIT3D_GUADES_Project_MVC/Web.config`, find `<connectionStrings>` and change only the
`Server=` part, for example:

| Your SQL Server | Use this |
|---|---|
| SQL Server Express (default) | `localhost\SQLEXPRESS` *(already set)* |
| Default SQL Server instance | `localhost` or `.` |
| Visual Studio LocalDB | `(localdb)\MSSQLLocalDB` |

Keep `Database=QCU-CRAM_DB` and `MultipleActiveResultSets=True` as they are.

---

## 4. Run the website

1. Double-click **`BSIT3D_GUADES_Project_MVC.slnx`** to open it in Visual Studio 2022.  
   *(If your Visual Studio is older and cannot open `.slnx`, open `BSIT3D_GUADES_Project_MVC/BSIT3D_GUADES_Project_MVC.csproj` instead.)*
2. Wait for the NuGet packages to restore (status bar at the bottom). If it does not start by itself:
   **Tools → NuGet Package Manager → Restore NuGet Packages**.
3. Press **F5** (or the green ▶ **IIS Express** button). The site opens in your browser at
   `https://localhost:44363/`, which goes to the **Login page**.
4. If the browser warns about the development certificate, choose **Yes / Trust** when Visual Studio asks to trust the IIS Express certificate.

**Important:** start the website at least once after running the SQL script. On its first start it creates the admin account.

---

## 5. Sign in

On the Login page, pick the account type with the **Student / Admin** option, then sign in:

| Role | Option | Username | Password |
|---|---|---|---|
| **Admin (library assistant)** | Admin | `admin` | `admin123` |
| **Student** | Student | your student number, e.g. `23-0001` | the password you chose |

- To create a student account, click **Register** on the Login page. Student number format is `23-0001`; the password needs
  at least 8 characters with an uppercase letter, a lowercase letter, a number and a symbol (for example `Student@123`).
- Change the admin password after the first sign-in (Change Password page).

### What to look at

**As a student**
- **Dashboard** and **Reserve**: pick a date, time slot and room, enter the group members (5 to 10) and submit.
- **My Reservations**: view, cancel and print your bookings.
- **Notifications** and **Profile**: updates on your bookings, personal details and password.

**As the admin**
- **Dashboard** and **Queue**: review pending reservations, approve, decline or reassign a room.
- **Check-In**: mark students as arrived. Unclaimed bookings are forfeited automatically after the grace period.
- **Records**, **Students**, **Restrictions**: full booking history, student accounts, and restricted students.
- **Rooms**, **Time Slots**, **Settings**, **Admin Users**: manage the rooms, schedule, rules and assistants.
- **Reports**: daily schedule, analytics charts and printable bookings.
- **Dev Tools**: shifts the system clock so the automatic rules (forfeits, restrictions) can be demonstrated quickly.

---

## 6. Session security (built in)

- Student pages and admin pages cannot be opened by the other role.
- After **logging out**, the browser **Back** button does not bring back any page you opened before.
- While **logged in**, the Login and Register pages cannot be opened; you are sent to your own dashboard until you log out.

---

## 7. Troubleshooting

| Problem | Fix |
|---|---|
| *"Cannot open database QCU-CRAM_DB"* or *"A network-related error…"* | Run the SQL script in section 2, and check the `Server=` in section 3 matches your SQL Server name. |
| *Login fails for `admin`* | Choose the **Admin** option (not Student). Make sure the SQL script finished with no errors, then restart the website. |
| Reserve page shows no rooms or time slots | Run `QCU-CRAM_Script.sql` again (section 2). |
| Page shows no styles or the build fails on missing packages | Restore NuGet packages (section 4, step 2) and rebuild. |
| Port 44363 is already in use | Close other IIS Express sites, or change the port in the project's **Properties → Web** tab. |
| *Visual Studio cannot open the .slnx file* | Open the `.csproj` file instead (section 4, step 1). |
