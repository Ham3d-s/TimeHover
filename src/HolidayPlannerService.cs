using System;
using System.Collections.Generic;
using System.Globalization;

namespace TimeHover
{
    public class TravelOpportunity
    {
        public bool IsBridgeLeave { get; set; }
        public int TotalOffDays { get; set; }
        public int RequiredLeaveDays { get; set; }
        public int DaysUntilStart { get; set; }
        public string Headline { get; set; }
        public string Details { get; set; }
    }

    public static class HolidayPlannerService
    {
        private static readonly PersianCalendar Pc = new PersianCalendar();
        private static readonly HijriCalendar Hc = new HijriCalendar();

        public static TravelOpportunity FindBestOpportunity(DateTime iranToday, AppSettings settings)
        {
            if (settings == null || !settings.ShowHolidayPlanner) return null;

            int lookahead = Math.Max(7, Math.Min(60, settings.HolidayLookaheadDays));
            int minTrip = Math.Max(2, settings.MinTripDays);
            int maxBridge = Math.Max(0, Math.Min(2, settings.MaxBridgeLeaveDays));

            // Evaluate day-by-day status for [today .. today + lookahead + 4]
            int horizon = lookahead + 5;
            bool[] isOff = new bool[horizon];
            string[] holidayReason = new string[horizon];
            DateTime[] dates = new DateTime[horizon];

            for (int i = 0; i < horizon; i++)
            {
                DateTime d = iranToday.Date.AddDays(i);
                dates[i] = d;
                string reason = GetOfficialHolidayName(d, settings.HijriAdjustment);
                bool weekend = (d.DayOfWeek == DayOfWeek.Friday) ||
                               (settings.ThursdayIsWeekend && d.DayOfWeek == DayOfWeek.Thursday);
                isOff[i] = weekend || !string.IsNullOrEmpty(reason);
                holidayReason[i] = reason;
            }

            TravelOpportunity best = null;
            int bestScore = -1;

            // Scan every possible trip window starting within [0 .. lookahead]
            for (int start = 0; start <= lookahead; start++)
            {
                // Window must start on an off-day
                if (!isOff[start]) continue;

                int leaveUsed = 0;
                List<DateTime> leaveDays = new List<DateTime>();
                int lastOffIndex = start;

                for (int end = start; end < horizon; end++)
                {
                    if (!isOff[end])
                    {
                        leaveUsed++;
                        if (leaveUsed > maxBridge) break;
                        leaveDays.Add(dates[end]);
                    }
                    else
                    {
                        lastOffIndex = end;
                    }
                }

                // Trim trailing leave days
                int totalDays = lastOffIndex - start + 1;
                int actualLeave = 0;
                List<DateTime> actualLeaveList = new List<DateTime>();
                bool hasOfficialHoliday = false;

                for (int k = start; k <= lastOffIndex; k++)
                {
                    if (!isOff[k])
                    {
                        actualLeave++;
                        actualLeaveList.Add(dates[k]);
                    }
                    if (!string.IsNullOrEmpty(holidayReason[k]))
                    {
                        hasOfficialHoliday = true;
                    }
                }

                // Only recommend if:
                // - Meets minimum trip length
                // - Contains at least one official holiday (or >= 3 consecutive days) so normal Fri/Thu weekends aren't spammy
                bool interesting = (totalDays >= minTrip) && (hasOfficialHoliday || totalDays >= 3);
                if (!interesting) continue;
                if (actualLeave > 0 && totalDays < (actualLeave + 3)) continue;

                // Score prefers longer breaks with fewer leave days and closer start date
                int score = (totalDays * 100) - (actualLeave * 45) - (start * 2);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = BuildOpportunityText(dates[start], dates[lastOffIndex], totalDays, actualLeaveList, start, settings.HijriAdjustment);
                }
            }

            return best;
        }

        private static TravelOpportunity BuildOpportunityText(
            DateTime startDate,
            DateTime endDate,
            int totalDays,
            List<DateTime> leaveDays,
            int daysUntil,
            int hijriAdj)
        {
            CalendarDateInfo sInfo = CalendarEngine.FromGregorian(startDate, startDate, hijriAdj);
            CalendarDateInfo eInfo = CalendarEngine.FromGregorian(endDate, endDate, hijriAdj);

            TravelOpportunity op = new TravelOpportunity();
            op.IsBridgeLeave = (leaveDays.Count > 0);
            op.TotalOffDays = totalDays;
            op.RequiredLeaveDays = leaveDays.Count;
            op.DaysUntilStart = daysUntil;

            string rangeText = string.Format("{0} {1} {2} تا {3} {4} {5}",
                sInfo.ShamsiWeekdayName, CalendarEngine.ToPersianDigits(sInfo.ShamsiDay), sInfo.ShamsiMonthName,
                eInfo.ShamsiWeekdayName, CalendarEngine.ToPersianDigits(eInfo.ShamsiDay), eInfo.ShamsiMonthName);

            if (leaveDays.Count == 0)
            {
                op.Headline = string.Format("فرصت {0} روز تعطیلی متصل!", CalendarEngine.ToPersianDigits(totalDays));
                op.Details = rangeText;
            }
            else
            {
                List<string> leaveNames = new List<string>();
                for (int i = 0; i < leaveDays.Count; i++)
                {
                    CalendarDateInfo li = CalendarEngine.FromGregorian(leaveDays[i], leaveDays[i], hijriAdj);
                    leaveNames.Add(string.Format("{0} ({1} {2})",
                        li.ShamsiWeekdayName, CalendarEngine.ToPersianDigits(li.ShamsiDay), li.ShamsiMonthName));
                }

                op.Headline = string.Format("با {0} روز مرخصی، {1} روز سفر برو!",
                    CalendarEngine.ToPersianDigits(leaveDays.Count),
                    CalendarEngine.ToPersianDigits(totalDays));
                op.Details = string.Format("مرخصی {0}  •  {1}", string.Join(" و ", leaveNames.ToArray()), rangeText);
            }

            return op;
        }

        // Official Iranian Solar (Shamsi) & Lunar (Hijri) public holidays
        public static string GetOfficialHolidayName(DateTime date, int hijriAdjustment)
        {
            int sm = Pc.GetMonth(date);
            int sd = Pc.GetDayOfMonth(date);

            // Fixed Solar Holidays
            if (sm == 1 && sd >= 1 && sd <= 4) return "تعطیلات نوروز";
            if (sm == 1 && sd == 12) return "روز جمهوری اسلامی";
            if (sm == 1 && sd == 13) return "روز طبیعت";
            if (sm == 3 && sd == 14) return "رحلت امام خمینی";
            if (sm == 3 && sd == 15) return "قیام ۱۵ خرداد";
            if (sm == 11 && sd == 22) return "پیروزی انقلاب اسلامی";
            if (sm == 12 && sd == 29) return "ملی شدن صنعت نفت";

            // Fixed Lunar (Hijri) Holidays in Iran
            Hc.HijriAdjustment = hijriAdjustment;
            int hm = Hc.GetMonth(date);
            int hd = Hc.GetDayOfMonth(date);

            if (hm == 1 && hd == 9) return "تاسوعای حسینی";
            if (hm == 1 && hd == 10) return "عاشورای حسینی";
            if (hm == 2 && hd == 20) return "اربعین حسینی";
            if (hm == 2 && hd == 28) return "رحلت پیامبر اکرم";
            if (hm == 2 && (hd == 30 || (hd == 29 && Hc.GetDaysInMonth(Hc.GetYear(date), 2) == 29))) return "شهادت امام رضا (ع)";
            if (hm == 3 && hd == 8) return "شهادت امام حسن عسکری (ع)";
            if (hm == 3 && hd == 17) return "ولادت پیامبر اکرم و امام صادق (ع)";
            if (hm == 6 && hd == 3) return "شهادت حضرت فاطمه (س)";
            if (hm == 7 && hd == 13) return "ولادت امام علی (ع)";
            if (hm == 7 && hd == 27) return "مبعث پیامبر اکرم";
            if (hm == 8 && hd == 15) return "ولادت حضرت مهدی (عج)";
            if (hm == 9 && hd == 21) return "شهادت امام علی (ع)";
            if (hm == 10 && (hd == 1 || hd == 2)) return "عید سعید فطر";
            if (hm == 10 && hd == 25) return "شهادت امام جعفر صادق (ع)";
            if (hm == 12 && hd == 10) return "عید سعید قربان";
            if (hm == 12 && hd == 18) return "عید سعید غدیر خم";

            return string.Empty;
        }
    }
}
