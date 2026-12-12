using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;
using BSIT3D_GUADES_Project_MVC.QCUCRAM_Helpers;
using BSIT3D_GUADES_Project_MVC.QCUCRAM_Models;

namespace BSIT3D_GUADES_Project_MVC.QCUCRAM_Data
{
    /// <summary>
    /// Rooms, time slots, Settings and the availability grid - everything the admin
    /// maintains and every page reads.
    /// </summary>
    public class QCUCRAM_ContentRepository : IDisposable
    {
        private readonly QCUCRAM_Db _db;

        public QCUCRAM_ContentRepository() : this(new QCUCRAM_Db()) { }

        public QCUCRAM_ContentRepository(QCUCRAM_Db db)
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
        // Same statuses as QCUCRAM_Status.FreeListSql, as an array LINQ can translate to IN (...).
        private static readonly string[] FreeStatuses = { "Declined", "Cancelled", "Forfeited" };

        public void Dispose()
        {
            if (_db != null) { _db.Dispose(); }
        }

        // =================================================================
        //  Rooms
        // =================================================================

        public List<QCUCRAM_Room> GetRooms(bool activeOnly = false)
        {
            var query = _db.Context.Rooms.AsNoTracking().AsQueryable();
            if (activeOnly) { query = query.Where(r => r.IsActive); }
            return query.OrderBy(r => r.RoomName).ToList();
        }

        public QCUCRAM_Room GetRoom(int roomId)
        {
            return _db.Context.Rooms.AsNoTracking().FirstOrDefault(r => r.RoomID == roomId);
        }

        /// <summary>0 = OK, 1 = name taken, 3 = invalid input. newId is set on success.</summary>
        public int InsertRoom(string roomName, int minCapacity, int maxCapacity, out int newId)
        {
            newId = 0;
            string name = (roomName ?? "").Trim();

            if (name.Length == 0 || name.Length > 50) { return 3; }
            if (minCapacity < 1 || maxCapacity < minCapacity) { return 3; }
            if (_db.Context.Rooms.Any(r => r.RoomName == name)) { return 1; }

            try
            {
                var room = new QCUCRAM_Room
                {
                    RoomName = name, MinCapacity = minCapacity, MaxCapacity = maxCapacity, IsActive = true
                };
                _db.Context.Rooms.Add(room);
                _db.Save();

                newId = room.RoomID;
                return 0;
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627) { return 1; }
                throw;
            }
        }

        /// <summary>0 = OK, 1 = name taken, 2 = not found, 3 = invalid.</summary>
        public int UpdateRoom(int roomId, string roomName, int minCapacity, int maxCapacity, bool isActive)
        {
            string name = (roomName ?? "").Trim();

            if (name.Length == 0 || name.Length > 50) { return 3; }
            if (minCapacity < 1 || maxCapacity < minCapacity) { return 3; }

            var room = _db.Context.Rooms.FirstOrDefault(r => r.RoomID == roomId);
            if (room == null) { return 2; }
            if (_db.Context.Rooms.Any(r => r.RoomName == name && r.RoomID != roomId)) { return 1; }

            room.RoomName = name;
            room.MinCapacity = minCapacity;
            room.MaxCapacity = maxCapacity;
            room.IsActive = isActive;
            _db.Save();
            return 0;
        }

        public int SetRoomActive(int roomId, bool isActive)
        {
            var room = _db.Context.Rooms.FirstOrDefault(r => r.RoomID == roomId);
            if (room == null) { return 0; }

            room.IsActive = isActive;
            _db.Save();
            return 1;
        }

        /// <summary>Returns -1 when the room still has reservations (FK), 0 when it was deleted.</summary>
        public int DeleteRoom(int roomId)
        {
            var room = _db.Context.Rooms.FirstOrDefault(r => r.RoomID == roomId);
            if (room == null) { return 0; }

            try
            {
                _db.Context.Rooms.Remove(room);
                return _db.Save();
            }
            catch (SqlException ex)
            {
                if (ex.Number == 547) { return -1; }
                throw;
            }
        }

        // =================================================================
        //  Time slots
        // =================================================================

        public List<QCUCRAM_TimeSlot> GetTimeSlots(bool activeOnly = false)
        {
            var query = _db.Context.TimeSlots.AsNoTracking().AsQueryable();
            if (activeOnly) { query = query.Where(t => t.IsActive); }
            return query.OrderBy(t => t.StartTime).ToList();
        }

        public QCUCRAM_TimeSlot GetTimeSlot(int timeSlotId)
        {
            return _db.Context.TimeSlots.AsNoTracking().FirstOrDefault(t => t.TimeSlotID == timeSlotId);
        }

        /// <summary>"9:00 AM - 10:00 AM" for a slot id; empty when the slot is gone.</summary>
        public string GetSlotLabel(int timeSlotId)
        {
            QCUCRAM_TimeSlot slot = GetTimeSlot(timeSlotId);
            return slot == null ? "" : QCUCRAM_ReservationInfo.FormatSlot(slot.StartTime, slot.EndTime);
        }

        /// <summary>0 = OK, 1 = start time taken, 3 = invalid (end must be after start).</summary>
        public int InsertTimeSlot(TimeSpan startTime, TimeSpan endTime, out int newId)
        {
            newId = 0;
            if (endTime <= startTime) { return 3; }
            if (_db.Context.TimeSlots.Any(t => t.StartTime == startTime)) { return 1; }

            try
            {
                var slot = new QCUCRAM_TimeSlot { StartTime = startTime, EndTime = endTime, IsActive = true };
                _db.Context.TimeSlots.Add(slot);
                _db.Save();

                newId = slot.TimeSlotID;
                return 0;
            }
            catch (SqlException ex)
            {
                if (ex.Number == 2601 || ex.Number == 2627) { return 1; }
                throw;
            }
        }

        /// <summary>0 = OK, 1 = start time taken, 2 = not found, 3 = invalid.</summary>
        public int UpdateTimeSlot(int timeSlotId, TimeSpan startTime, TimeSpan endTime, bool isActive)
        {
            if (endTime <= startTime) { return 3; }

            var slot = _db.Context.TimeSlots.FirstOrDefault(t => t.TimeSlotID == timeSlotId);
            if (slot == null) { return 2; }
            if (_db.Context.TimeSlots.Any(t => t.StartTime == startTime && t.TimeSlotID != timeSlotId)) { return 1; }

            slot.StartTime = startTime;
            slot.EndTime = endTime;
            slot.IsActive = isActive;
            _db.Save();
            return 0;
        }

        public int SetTimeSlotActive(int timeSlotId, bool isActive)
        {
            var slot = _db.Context.TimeSlots.FirstOrDefault(t => t.TimeSlotID == timeSlotId);
            if (slot == null) { return 0; }

            slot.IsActive = isActive;
            _db.Save();
            return 1;
        }

        /// <summary>Returns -1 when the slot is still used by a reservation.</summary>
        public int DeleteTimeSlot(int timeSlotId)
        {
            var slot = _db.Context.TimeSlots.FirstOrDefault(t => t.TimeSlotID == timeSlotId);
            if (slot == null) { return 0; }

            try
            {
                _db.Context.TimeSlots.Remove(slot);
                return _db.Save();
            }
            catch (SqlException ex)
            {
                if (ex.Number == 547) { return -1; }
                throw;
            }
        }

        // =================================================================
        //  Settings
        // =================================================================

        public List<QCUCRAM_Setting> GetAllSettings()
        {
            return _db.Context.Settings.AsNoTracking().OrderBy(s => s.SettingKey).ToList();
        }

        public string GetSetting(string key, string defaultValue = null)
        {
            var row = _db.Context.Settings.AsNoTracking().FirstOrDefault(s => s.SettingKey == key);
            return (row == null || row.SettingValue == null) ? defaultValue : row.SettingValue;
        }

        public int GetSettingInt(string key, int defaultValue = 0)
        {
            int parsed;
            return int.TryParse(GetSetting(key), out parsed) ? parsed : defaultValue;
        }

        public bool GetSettingBool(string key, bool defaultValue = false)
        {
            bool parsed;
            return bool.TryParse(GetSetting(key), out parsed) ? parsed : defaultValue;
        }

        /// <summary>
        /// UPDATE first, INSERT when the key does not exist yet (port of SettingsHelper.Set).
        /// Clears the cached clock offset so a DevTimeOffsetMinutes change takes effect at once.
        /// </summary>
        public void SetSetting(string key, string value)
        {
            var row = _db.Context.Settings.FirstOrDefault(s => s.SettingKey == key);
            if (row == null)
            {
                _db.Context.Settings.Add(new QCUCRAM_Setting { SettingKey = key, SettingValue = value });
            }
            else
            {
                row.SettingValue = value;
            }
            _db.Save();

            QCUCRAM_Clock.Invalidate();
        }

        public int DeleteSetting(string key)
        {
            int rows = 0;
            var row = _db.Context.Settings.FirstOrDefault(s => s.SettingKey == key);
            if (row != null)
            {
                _db.Context.Settings.Remove(row);
                rows = _db.Save();
            }
            QCUCRAM_Clock.Invalidate();
            return rows;
        }

        /// <summary>
        /// The booking-rules HTML, built from Settings and the active time slots.
        /// ONE source of wording for the Availability pop-up and the Reserve card, so the
        /// two can never drift apart. Port of SettingsHelper.BuildRulesHtml.
        /// </summary>
        public string BuildRulesHtml()
        {
            int ahead = GetSettingInt("AdvanceBookingDays", 1);
            int grace = GetSettingInt("GraceMinutes", 15);
            int threshold = Math.Max(1, GetSettingInt("NoShowThreshold", 3));
            int restrictDays = GetSettingInt("RestrictionDays", 7);

            string aheadText = ahead <= 0
                ? "Reserve for <strong>today only</strong>."
                : ahead == 1
                    ? "<strong>Reserve one day in advance only.</strong> Bookings are made for tomorrow; same-day requests are not accepted."
                    : "<strong>Reserve exactly " + ahead + " days in advance.</strong> Same-day requests are not accepted.";

            string slotText = "Time slots are set by the library.";
            try
            {
                List<QCUCRAM_TimeSlot> slots = GetTimeSlots(true);
                if (slots.Count > 0)
                {
                    TimeSpan first = slots[0].StartTime;
                    TimeSpan last = slots[0].EndTime;
                    foreach (QCUCRAM_TimeSlot s in slots)
                    {
                        if (s.StartTime < first) { first = s.StartTime; }
                        if (s.EndTime > last) { last = s.EndTime; }
                    }

                    DateTime d = DateTime.Today;
                    string from = d.Add(first).ToString("h:mm tt", CultureInfo.InvariantCulture);
                    string to = d.Add(last).ToString("h:mm tt", CultureInfo.InvariantCulture);
                    int n = slots.Count;

                    slotText = "<strong>Time slots:</strong> " + n + " slot" + (n == 1 ? "" : "s") +
                               " from " + from + " to " + to +
                               ". Collaboration rooms are at the San Bartolome branch.";
                }
            }
            catch
            {
                // The rules must still render if the slot lookup fails.
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("<ol class=\"qcu-rules-list\">");
            sb.Append("<li>").Append(aheadText).Append("</li>");
            sb.Append("<li><strong>Bring the physical QCID of all members.</strong> The library assistant verifies it when you claim the room.</li>");
            sb.Append("<li><strong>Claim within ").Append(grace).Append(" minutes</strong> of the slot start, or the booking is forfeited.</li>");
            sb.Append("<li><strong>Maximum of 1 hour per day</strong> per requester (one active reservation per date).</li>");
            sb.Append("<li><strong>Group size: 5 to 10 members.</strong> Every member's name must be listed.</li>");
            sb.Append("<li>").Append(slotText).Append("</li>");
            sb.Append("<li><strong>No eating or drinking</strong> inside the collaboration rooms.</li>");
            sb.Append("<li><strong>Pending requests hold the slot</strong> and must be reviewed by the library assistant before the slot starts, or they expire.</li>");
            sb.Append("<li><strong>Cancelling</strong> before the slot starts is not a no-show.</li>");
            sb.Append("<li><strong>No-shows:</strong> after ").Append(threshold).Append(" forfeiture")
              .Append(threshold == 1 ? "" : "s")
              .Append(" you cannot book for ").Append(restrictDays).Append(" day")
              .Append(restrictDays == 1 ? "" : "s")
              .Append(". The restriction lifts automatically afterwards and your strikes reset.</li>");
            sb.Append("</ol>");
            return sb.ToString();
        }

        // =================================================================
        //  Availability grid
        // =================================================================

        /// <summary>
        /// Every held slot on a date, for the grid. Only "active" reservations count,
        /// which is exactly the definition UX_Res_ActiveSlot enforces.
        /// </summary>
        public List<QCUCRAM_AvailabilityCell> GetAvailability(DateTime date)
        {
            DateTime day = date.Date;
            return _db.Context.Reservations
                .Where(r => r.ReservationDate == day && !FreeStatuses.Contains(r.Status))
                .Select(r => new QCUCRAM_AvailabilityCell
                {
                    RoomId = r.RoomID, TimeSlotId = r.TimeSlotID, ReservationId = r.ReservationID, Status = r.Status
                })
                .ToList();
        }

        /// <summary>
        /// True when that room + slot is already held on that date. Pass ignoreReservationId
        /// to exclude one row (used by Reassign so a booking does not block itself).
        /// </summary>
        public bool IsSlotTaken(DateTime date, int roomId, int timeSlotId, int? ignoreReservationId = null)
        {
            DateTime day = date.Date;
            var query = _db.Context.Reservations.Where(r => r.RoomID == roomId && r.TimeSlotID == timeSlotId
                && r.ReservationDate == day && !FreeStatuses.Contains(r.Status));

            if (ignoreReservationId.HasValue)
            {
                int ignore = ignoreReservationId.Value;
                query = query.Where(r => r.ReservationID != ignore);
            }
            return query.Any();
        }

        /// <summary>How many slots are held on a date (dashboard "occupancy" card).</summary>
        public int CountTakenSlots(DateTime date)
        {
            DateTime day = date.Date;
            return _db.Context.Reservations.Count(r => r.ReservationDate == day && !FreeStatuses.Contains(r.Status));
        }
    }
}
