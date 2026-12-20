using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TunasRidean.ServiceQueue.Domain.Contracts;
using TunasRidean.ServiceQueue.Domain.Entities;
using TunasRidean.ServiceQueue.Domain.Enums;

namespace TunasRidean.ServiceQueue.Domain.Services
{
    public static class QueueBusinessRules
    {
        /// <summary>
        /// Normalizes Indonesian license plates (e.g. "b 1234 xyz" -> "B 1234 XYZ" display, "B1234XYZ" normalized key).
        /// </summary>
        public static string NormalizePlateKey(string plateNumber)
        {
            if (string.IsNullOrWhiteSpace(plateNumber))
                return string.Empty;

            return Regex.Replace(plateNumber.Trim().ToUpperInvariant(), @"[^A-Z0-9]", string.Empty);
        }

        public static string FormatPlateDisplay(string plateNumber)
        {
            var key = NormalizePlateKey(plateNumber);
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            // Standard Indonesian plate pattern: 1-2 letters + 1-4 digits + 0-3 letters (e.g. B 1234 XYZ)
            var match = Regex.Match(key, @"^([A-Z]{1,2})(\d{1,4})([A-Z]{0,3})$");
            if (match.Success)
            {
                var p1 = match.Groups[1].Value;
                var p2 = match.Groups[2].Value;
                var p3 = match.Groups[3].Value;
                return string.IsNullOrEmpty(p3) ? $"{p1} {p2}" : $"{p1} {p2} {p3}";
            }

            return plateNumber.Trim().ToUpperInvariant();
        }

        /// <summary>
        /// Formats queue ticket number: B-001 (Booking) or N-001 (Non-Booking).
        /// </summary>
        public static string FormatQueueNumber(QueueType queueType, int sequence)
        {
            if (sequence < 1)
                throw new ArgumentOutOfRangeException(nameof(sequence), "Sequence must be >= 1.");

            var prefix = queueType == QueueType.Booking ? "B" : "N";
            return $"{prefix}-{sequence:000}";
        }

        /// <summary>
        /// Evaluates IDMS reservations against E2 (BookingToleranceDays: 0 = unlimited, 1..7 = +/- N days)
        /// and E11 (multiple bookings for same plate -> select reservation closest to current time).
        /// </summary>
        public static IdmsReservationDto SelectEligibleBooking(
            IEnumerable<IdmsReservationDto> reservations,
            DateTime currentLocalTime,
            int bookingToleranceDays)
        {
            if (reservations == null)
                return null;

            if (bookingToleranceDays < 0 || bookingToleranceDays > 7)
                throw new ArgumentOutOfRangeException(nameof(bookingToleranceDays), "Booking tolerance days must be between 0 (unlimited) and 7.");

            var today = currentLocalTime.Date;
            var eligible = new List<IdmsReservationDto>();

            foreach (var r in reservations)
            {
                if (r == null) continue;
                if (!string.IsNullOrEmpty(r.Status) &&
                    r.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (bookingToleranceDays == 0)
                {
                    // 0 = tanpa batas: reservasi tanggal kapan pun tetap dianggap Booking (Catatan #2)
                    eligible.Add(r);
                }
                else
                {
                    var dayDiff = Math.Abs((r.ScheduledArrivalDateAndTime.Date - today).TotalDays);
                    if (dayDiff <= bookingToleranceDays)
                    {
                        eligible.Add(r);
                    }
                }
            }

            if (eligible.Count == 0)
                return null;

            // E11: Booking ganda -> ambil reservasi dengan jam terdekat ke waktu sekarang
            return eligible
                .OrderBy(r => Math.Abs((r.ScheduledArrivalDateAndTime - currentLocalTime).TotalSeconds))
                .First();
        }

        /// <summary>
        /// Converts queue number "B-003" to spoken Indonesian "B 3" (removes leading zeros).
        /// </summary>
        public static string ToSpokenQueueNumber(string queueNumber)
        {
            if (string.IsNullOrWhiteSpace(queueNumber))
                return string.Empty;

            var parts = queueNumber.Split('-');
            if (parts.Length == 2 && int.TryParse(parts[1], out var num))
            {
                return $"{parts[0]} {num}";
            }

            return queueNumber.Replace("-", " ");
        }

        /// <summary>
        /// Formats plate for Indonesian TTS so letters and numbers are pronounced clearly:
        /// "B 1234 XYZ" -> "B 1 2 3 4 X Y Z" (or standard Indonesian reading "B 1234 X Y Z").
        /// </summary>
        public static string ToSpokenPlate(string plateDisplay)
        {
            var formatted = FormatPlateDisplay(plateDisplay);
            if (string.IsNullOrEmpty(formatted))
                return string.Empty;

            var parts = formatted.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                var part = parts[i];
                // Spell letter groups individually so Indonesian TTS pronounces "X Y Z" instead of "ziz"
                if (Regex.IsMatch(part, @"^[A-Z]+$"))
                {
                    sb.Append(string.Join(" ", part.ToCharArray()));
                }
                else
                {
                    sb.Append(part);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Builds Indonesian TTS announcement text per Note #11:
        /// "Nomor antrian B 3, kendaraan B 1234 XYZ, silakan menuju meja 2"
        /// </summary>
        public static string BuildVoiceAnnouncementText(
            BranchConfig branch,
            string queueNumber,
            string plateNumber,
            int counterNumber,
            AnnouncementType type)
        {
            var template = type == AnnouncementType.PaymentCounterCall
                ? (branch?.PaymentVoiceTemplate ?? "Nomor antrian {QueueSpoken}, kendaraan {PlateSpoken}, pekerjaan selesai, silakan menuju kasir meja {CounterNumber} untuk proses pembayaran")
                : (branch?.CallVoiceTemplate ?? "Nomor antrian {QueueSpoken}, kendaraan {PlateSpoken}, silakan menuju meja {CounterNumber}");

            return template
                .Replace("{QueueNumber}", queueNumber ?? string.Empty)
                .Replace("{QueueSpoken}", ToSpokenQueueNumber(queueNumber))
                .Replace("{PlateNumber}", FormatPlateDisplay(plateNumber))
                .Replace("{PlateSpoken}", ToSpokenPlate(plateNumber))
                .Replace("{CounterNumber}", counterNumber.ToString());
        }

        /// <summary>
        /// Validates whether a Service Advisor is eligible to call the given queue type.
        /// SA flagged IsBookingOnly ("Khusus Booking") may ONLY call Booking tickets (Note #1).
        /// </summary>
        public static bool CanServiceAdvisorCall(ServiceAdvisor sa, QueueType queueType)
        {
            if (sa == null || !sa.IsActive)
                return false;

            if (sa.IsBookingOnly && queueType != QueueType.Booking)
                return false;

            return true;
        }

        /// <summary>
        /// Selects next queue candidate for "Panggil Berikutnya":
        /// Booking always prioritized first (FIFO), then Non-Booking (unless SA is Khusus Booking).
        /// </summary>
        public static ServiceQueueRecord SelectNextQueueForAdvisor(
            IEnumerable<ServiceQueueRecord> waitingQueues,
            ServiceAdvisor sa)
        {
            if (waitingQueues == null || sa == null || !sa.IsActive)
                return null;

            var candidates = waitingQueues
                .Where(q => q.QueueStatus == QueueStatus.CheckIn && q.CallStatus == CallStatus.Waiting)
                .Where(q => CanServiceAdvisorCall(sa, q.QueueType))
                .OrderBy(q => q.QueueType == QueueType.Booking ? 0 : 1)
                .ThenBy(q => q.CheckInTime)
                .ThenBy(q => q.SequenceNumber);

            return candidates.FirstOrDefault();
        }

        /// <summary>
        /// E4: Plate number may only be edited before the ticket has been called (Waiting state in CheckIn).
        /// </summary>
        public static bool CanEditPlateNumber(ServiceQueueRecord queue)
        {
            return queue != null
                && queue.QueueStatus == QueueStatus.CheckIn
                && queue.CallStatus == CallStatus.Waiting;
        }

        /// <summary>
        /// Gate Out validation rule (Note #6):
        /// - Fleet: allowed to Gate Out without payment (via plate number check against IDMS PKB).
        /// - Retail: MUST be paid and present valid QR Gate Pass.
        /// </summary>
        public static GateOutValidationResult ValidateGateOut(
            CustomerType customerType,
            bool isPaid,
            bool usedQrGatePass,
            QueueStatus currentStatus)
        {
            if (currentStatus == QueueStatus.GateOut)
                return new GateOutValidationResult(false, "Kendaraan sudah tercatat Gate Out sebelumnya.");

            if (currentStatus == QueueStatus.Cancelled || currentStatus == QueueStatus.NoShow)
                return new GateOutValidationResult(false, $"Antrian berstatus {currentStatus} tidak dapat melakukan Gate Out.");

            if (customerType == CustomerType.Fleet)
            {
                return new GateOutValidationResult(true, "Customer Fleet diizinkan Gate Out tanpa pelunasan (sesuai kebijakan PKB Fleet IDMS).");
            }

            // Retail
            if (!isPaid)
                return new GateOutValidationResult(false, "Customer Retail wajib melunasi pembayaran terlebih dahulu sebelum Gate Out.");

            if (!usedQrGatePass)
                return new GateOutValidationResult(false, "Customer Retail wajib melakukan scan QR Gate Pass untuk Gate Out.");

            return new GateOutValidationResult(true, "Gate Out Customer Retail berhasil diverifikasi via QR Gate Pass.");
        }

        /// <summary>
        /// Generates a deterministic-prefix unique QR Gate Pass token for paid Retail queues.
        /// </summary>
        public static string GenerateGatePassQrToken(string branchCode, DateTime queueDate, string queueNumber, string normalizedPlate)
        {
            var shortGuid = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            return $"TRGP|{branchCode}|{queueDate:yyyyMMdd}|{queueNumber}|{normalizedPlate}|{shortGuid}";
        }

        /// <summary>
        /// Computes KPI Wait Time (CheckIn -> ServiceStart) and Service Duration (ServiceStart -> ServiceEnd).
        /// </summary>
        public static double? CalculateMinutes(DateTime? start, DateTime? end)
        {
            if (!start.HasValue || !end.HasValue)
                return null;

            var diff = (end.Value - start.Value).TotalMinutes;
            return Math.Round(Math.Max(0, diff), 2);
        }

        /// <summary>
        /// Checks if current local time has reached or passed branch closing time (default 17:00) for E5 NoShow.
        /// </summary>
        public static bool IsPastClosingTime(DateTime localNow, string closingTimeHHmm)
        {
            if (string.IsNullOrWhiteSpace(closingTimeHHmm))
                closingTimeHHmm = "17:00";

            if (!TimeSpan.TryParse(closingTimeHHmm, out var closingTs))
                closingTs = new TimeSpan(17, 0, 0);

            return localNow.TimeOfDay >= closingTs;
        }
    }

    public sealed class GateOutValidationResult
    {
        public bool Allowed { get; }
        public string Reason { get; }

        public GateOutValidationResult(bool allowed, string reason)
        {
            Allowed = allowed;
            Reason = reason;
        }
    }
}
