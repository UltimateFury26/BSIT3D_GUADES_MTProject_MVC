using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Data.SqlClient;
using BSIT3D_GUADES_Project_MVC.QCUCRAM_Helpers;
using BSIT3D_GUADES_Project_MVC.QCUCRAM_Models;

namespace BSIT3D_GUADES_Project_MVC.QCUCRAM_Data
{
    /// <summary>
    /// Every read and write of dbo.AdminUsers (the library assistants).
    /// </summary>
    public class QCUCRAM_AdminUserRepository : IDisposable
    {
        private readonly QCUCRAM_Db _db;

        public QCUCRAM_AdminUserRepository() : this(new QCUCRAM_Db()) { }

        public QCUCRAM_AdminUserRepository(QCUCRAM_Db db)
        {
            if (db == null) { throw new ArgumentNullException("db"); }
            _db = db;
        }

        /// <summary>
        /// Releases the EF context this repository opened. The default constructor
        /// creates its own QCUCRAM_Db, so without this the SqlConnection behind it
        /// would only come back to the pool on finalisation - a slow leak under load.
        /// DbContext.Dispose is idempotent, so disposing an injected db twice is safe.
        /// </summary>
        // Tracked row, for updates and deletes.
        private QCUCRAM_AdminUser Find(int adminId)
        {
            return _db.Context.AdminUsers.FirstOrDefault(a => a.AdminID == adminId);
        }

        public void Dispose()
        {
            if (_db != null) { _db.Dispose(); }
        }

        // =================================================================
        //  Sign in
        // =================================================================

        /// <summary>
        /// 0 = OK, 1 = invalid credentials (including an inactive account), 2 = database failure.
        /// Only active accounts are considered, so a deactivated assistant gets the same
        /// answer as a wrong password (no account enumeration).
        /// </summary>
        public QCUCRAM_LoginResult Login(string username, string password)
        {
            QCUCRAM_AdminUser row;
            try
            {
                row = GetByUsername(username);
            }
            catch (Exception)
            {
                return new QCUCRAM_LoginResult { ResultCode = 2 };
            }

            if (row == null || string.IsNullOrEmpty(row.PasswordHash))
            {
                QCUCRAM_PasswordHash.Verify(password, QCUCRAM_PasswordHash.DummyHash);
                return new QCUCRAM_LoginResult { ResultCode = 1 };
            }

            if (!QCUCRAM_PasswordHash.Verify(password, row.PasswordHash) || !row.IsActive)
            {
                return new QCUCRAM_LoginResult { ResultCode = 1 };
            }

            return new QCUCRAM_LoginResult
            {
                ResultCode = 0, UserId = row.AdminID, Username = row.Username,
                FullName = row.FullName, Role = "Admin"
            };
        }

        // =================================================================
        //  Reads
        // =================================================================

        public QCUCRAM_AdminUser GetById(int adminId)
        {
            return _db.Context.AdminUsers.AsNoTracking().FirstOrDefault(a => a.AdminID == adminId);
        }

        public QCUCRAM_AdminUser GetByUsername(string username)
        {
            string user = (username ?? "").Trim();
            return _db.Context.AdminUsers.AsNoTracking().FirstOrDefault(a => a.Username == user);
        }

        public List<QCUCRAM_AdminUser> GetAll()
        {
            return _db.Context.AdminUsers.AsNoTracking().OrderBy(a => a.AdminID).ToList();
        }

        /// <summary>
        /// R05: AdminUsers.aspx.cs BindGrid lists the accounts ORDER BY Username
        /// (GetAll above sorts by AdminID for other callers).
        /// </summary>
        public List<QCUCRAM_AdminUser> GetAllByUsername()
        {
            return _db.Context.AdminUsers.AsNoTracking().OrderBy(a => a.Username).ToList();
        }

        public int Count()
        {
            return _db.Context.AdminUsers.Count();
        }

        /// <summary>
        /// The number an assistant occupies in the list, used for the "admin1, admin2 ..."
        /// temporary password. 1-based.
        /// </summary>
        public int GetPosition(int adminId)
        {
            return _db.Context.AdminUsers.Count(a => a.AdminID <= adminId);
        }

        // =================================================================
        //  Writes
        // =================================================================

        /// <summary>
        /// 0 = OK, 1 = username taken, 3 = invalid input.
        /// </summary>
        public int Insert(string username, string fullName, string password, out int newId)
        {
            newId = 0;

            string user = (username ?? "").Trim();
            string name = (fullName ?? "").Trim();

            if (user.Length < 3 || user.Length > 50) { return 3; }
            if (name.Length == 0 || name.Length > 120) { return 3; }
            if (string.IsNullOrEmpty(password)) { return 3; }
            if (_db.Context.AdminUsers.Any(a => a.Username == user)) { return 1; }

            try
            {
                var admin = new QCUCRAM_AdminUser
                {
                    Username = user, PasswordHash = QCUCRAM_PasswordHash.Hash(password),
                    FullName = name, IsActive = true
                };
                _db.Context.AdminUsers.Add(admin);
                _db.Save();

                newId = admin.AdminID;
                return 0;
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627) { return 1; }
                throw;
            }
        }

        /// <summary>0 = OK, 1 = username taken, 2 = not found, 3 = invalid.</summary>
        public int Update(int adminId, string username, string fullName)
        {
            string user = (username ?? "").Trim();
            string name = (fullName ?? "").Trim();

            if (user.Length < 3 || user.Length > 50) { return 3; }
            if (name.Length == 0 || name.Length > 120) { return 3; }

            var admin = Find(adminId);
            if (admin == null) { return 2; }
            if (_db.Context.AdminUsers.Any(a => a.Username == user && a.AdminID != adminId)) { return 1; }

            admin.Username = user;
            admin.FullName = name;
            _db.Save();
            return 0;
        }

        /// <summary>0 = OK, 1 = wrong current password, 2 = not found, 3 = new password too weak.</summary>
        /// <summary>
        /// Full-name-only edit, matching the source SaveEdit() (the username is fixed
        /// once the account exists). 0 = OK, 2 = not found, 3 = invalid.
        /// </summary>
        public int UpdateFullName(int adminId, string fullName)
        {
            string name = (fullName ?? "").Trim();
            if (name.Length == 0 || name.Length > 120) { return 3; }

            var admin = Find(adminId);
            if (admin == null) { return 2; }

            admin.FullName = name;
            _db.Save();
            return 0;
        }

        public int ChangePassword(int adminId, string currentPassword, string newPassword)
        {
            var admin = Find(adminId);
            if (admin == null) { return 2; }
            if (!QCUCRAM_PasswordHash.Verify(currentPassword, admin.PasswordHash)) { return 1; }
            if (QCUCRAM_PasswordHash.GetStrengthMessage(newPassword) != null) { return 3; }

            admin.PasswordHash = QCUCRAM_PasswordHash.Hash(newPassword);
            _db.Save();
            return 0;
        }

        /// <summary>Admin reset: sets a temporary password without asking for the old one.</summary>
        public int ResetPassword(int adminId, string temporaryPassword)
        {
            if (string.IsNullOrEmpty(temporaryPassword)) { return 3; }

            var admin = Find(adminId);
            if (admin == null) { return 2; }

            admin.PasswordHash = QCUCRAM_PasswordHash.Hash(temporaryPassword);
            _db.Save();
            return 0;
        }

        /// <summary>
        /// Activates or deactivates an assistant. Refuses to deactivate the last active one,
        /// because that would lock everybody out of the admin area.
        /// </summary>
        public int SetActive(int adminId, bool active)
        {
            if (!active)
            {
                // Port of AdminUsers.aspx.cs ToggleAdmin: the "at least one active admin" check and
                // the UPDATE run in ONE locked transaction, so two admins cannot disable each other
                // at the same moment and leave nobody able to sign in.
                _db.Execute(
                    @"SET XACT_ABORT ON;
                      BEGIN TRAN;
                      DECLARE @n INT = (SELECT COUNT(*) FROM AdminUsers WITH (UPDLOCK, HOLDLOCK) WHERE IsActive = 1);
                      UPDATE AdminUsers SET IsActive = 0
                       WHERE AdminID = @id AND IsActive = 1 AND @n > 1;
                      COMMIT;",
                    QCUCRAM_Db.P("@id", adminId));

                bool stillActive = _db.Any(
                    "SELECT COUNT(*) AS Total FROM AdminUsers WHERE AdminID = @id AND IsActive = 1",
                    QCUCRAM_Db.P("@id", adminId));
                return stillActive ? 4 : 1;   // 4 = would leave nobody able to sign in
            }

            var admin = Find(adminId);
            if (admin == null) { return 0; }

            admin.IsActive = true;
            _db.Save();
            return 1;
        }

        /// <summary>Deletes an assistant. Refuses to delete the last active one.</summary>
        public int Delete(int adminId)
        {
            if (!_db.Context.AdminUsers.Any(a => a.IsActive && a.AdminID != adminId)) { return 4; }

            var admin = Find(adminId);
            if (admin == null) { return 0; }

            try
            {
                _db.Context.AdminUsers.Remove(admin);
                return _db.Save();
            }
            catch (SqlException ex)
            {
                if (ex.Number == 547) { return -1; }
                throw;
            }
        }

        /// <summary>
        /// Creates the default account (admin / admin123) only when the table is empty.
        /// Port of DbSeeder.EnsureDefaultAdmin - the MVC equivalent of the Web Forms startup call.
        /// </summary>
        public bool EnsureDefaultAdmin()
        {
            if (_db.Context.AdminUsers.Any()) { return false; }

            _db.Context.AdminUsers.Add(new QCUCRAM_AdminUser
            {
                Username = "admin", PasswordHash = QCUCRAM_PasswordHash.Hash("admin123"),
                FullName = "Library Assistant", IsActive = true
            });
            return _db.Save() > 0;
        }
    }
}
