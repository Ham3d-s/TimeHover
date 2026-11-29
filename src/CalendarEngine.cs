using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TimeHover
{
    public class CalendarDateInfo
    {
        public DateTime GregorianDate { get; set; }

        public int ShamsiYear { get; set; }
        public int ShamsiMonth { get; set; }
        public int ShamsiDay { get; set; }
        public string ShamsiMonthName { get; set; }
        public string ShamsiWeekdayName { get; set; }

        public int QamariYear { get; set; }
        public int QamariMonth { get; set; }
        public int QamariDay { get; set; }
        public string QamariMonthName { get; set; }

        public int MiladiYear { get; set; }
        public int MiladiMonth { get; set; }
        public int MiladiDay { get; set; }
        public string MiladiMonthNameFa { get; set; }
        public string MiladiMonthNameEn { get; set; }
        public string MiladiWeekdayEn { get; set; }

        public bool IsFriday { get; set; }
        public bool IsToday { get; set; }

        public string ShamsiFullText
        {
            get
            {
                return string.Format("{0} {1} {2} {3}",
                    ShamsiWeekdayName,
                    CalendarEngine.ToPersianDigits(ShamsiDay),
                    ShamsiMonthName,
                    CalendarEngine.ToPersianDigits(ShamsiYear));
            }
        }

        public string ShamsiNumeric
        {
            get
            {
                return CalendarEngine.ToPersianDigits(
                    string.Format("{0:0000}/{1:00}/{2:00}", ShamsiYear, ShamsiMonth, ShamsiDay));
            }
        }

        public string QamariFullText
        {
            get
            {
                return string.Format("{0} {1} {2}",
                    CalendarEngine.ToPersianDigits(QamariDay),
                    QamariMonthName,
                    CalendarEngine.ToPersianDigits(QamariYear));
            }
        }

        public string QamariNumeric
        {
            get
            {
                return CalendarEngine.ToPersianDigits(
                    string.Format("{0:0000}/{1:00}/{2:00}", QamariYear, QamariMonth, QamariDay));
            }
        }

        public string MiladiFullText
        {
            get
            {
                return string.Format("{0} {1} {2}",
                    MiladiDay,
                    MiladiMonthNameEn,
                    MiladiYear);
            }
        }

        public string MiladiNumeric
        {
            get
            {
                return string.Format("{0:0000}-{1:00}-{2:00}", MiladiYear, MiladiMonth, MiladiDay);
            }
        }
    }

    public class MonthDayCell
    {
        public CalendarDateInfo DateInfo { get; set; }
        public bool IsCurrentMonth { get; set; }
        public bool IsToday { get; set; }
        public bool IsSelected { get; set; }
        public bool IsFriday { get; set; }
        public bool IsHoliday { get; set; }
    }

    public static class CalendarEngine
    {
        private static readonly PersianCalendar PersianCal = new PersianCalendar();
        private static readonly HijriCalendar HijriCal = new HijriCalendar();

        public static readonly string[] ShamsiMonths = new string[]
        {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };

        public static readonly string[] QamariMonths = new string[]
        {
            "محرم", "صفر", "ربیع‌الاول", "ربیع‌الثانی", "جمادی‌الاول", "جمادی‌الثانی",
            "رجب", "شعبان", "رمضان", "شوال", "ذی‌القعده", "ذی‌الحجه"
        };

        public static readonly string[] MiladiMonthsFa = new string[]
        {
            "ژانویه", "فوریه", "مارس", "آوریل", "مه", "ژوئن",
            "ژوئیه", "اوت", "سپتامبر", "اکتبر", "نوامبر", "دسامبر"
        };

        public static readonly string[] MiladiMonthsEn = new string[]
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December"
        };

        public static readonly string[] ShamsiWeekdaysShort = new string[]
        {
            "ش", "ی", "د", "س", "چ", "پ", "ج"
        };

        public static string GetPersianWeekday(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Saturday: return "شنبه";
                case DayOfWeek.Sunday: return "یکشنبه";
                case DayOfWeek.Monday: return "دوشنبه";
                case DayOfWeek.Tuesday: return "سه‌شنبه";
                case DayOfWeek.Wednesday: return "چهارشنبه";
                case DayOfWeek.Thursday: return "پنجشنبه";
                case DayOfWeek.Friday: return "جمعه";
                default: return string.Empty;
            }
        }

        public static int GetPersianDayOfWeekIndex(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Saturday: return 0;
                case DayOfWeek.Sunday: return 1;
                case DayOfWeek.Monday: return 2;
                case DayOfWeek.Tuesday: return 3;
                case DayOfWeek.Wednesday: return 4;
                case DayOfWeek.Thursday: return 5;
                case DayOfWeek.Friday: return 6;
                default: return 0;
            }
        }

        public static CalendarDateInfo FromGregorian(DateTime date, DateTime todayReference, int hijriAdjustment)
        {
            DateTime d = date.Date;
            DateTime t = todayReference.Date;

            int sYear = PersianCal.GetYear(d);
            int sMonth = PersianCal.GetMonth(d);
            int sDay = PersianCal.GetDayOfMonth(d);

            HijriCal.HijriAdjustment = hijriAdjustment;
            int qYear = HijriCal.GetYear(d);
            int qMonth = HijriCal.GetMonth(d);
            int qDay = HijriCal.GetDayOfMonth(d);

            CalendarDateInfo info = new CalendarDateInfo();
            info.GregorianDate = d;
            info.ShamsiYear = sYear;
            info.ShamsiMonth = sMonth;
            info.ShamsiDay = sDay;
            info.ShamsiMonthName = ShamsiMonths[sMonth - 1];
            info.ShamsiWeekdayName = GetPersianWeekday(d.DayOfWeek);

            info.QamariYear = qYear;
            info.QamariMonth = qMonth;
            info.QamariDay = qDay;
            info.QamariMonthName = QamariMonths[qMonth - 1];

            info.MiladiYear = d.Year;
            info.MiladiMonth = d.Month;
            info.MiladiDay = d.Day;
            info.MiladiMonthNameFa = MiladiMonthsFa[d.Month - 1];
            info.MiladiMonthNameEn = MiladiMonthsEn[d.Month - 1];
            info.MiladiWeekdayEn = d.ToString("dddd", CultureInfo.InvariantCulture);

            info.IsFriday = (d.DayOfWeek == DayOfWeek.Friday);
            info.IsToday = (d == t);
            return info;
        }

        public static DateTime FromShamsi(int year, int month, int day)
        {
            int maxDays = PersianCal.GetDaysInMonth(year, month);
            if (day > maxDays) day = maxDays;
            if (day < 1) day = 1;
            return PersianCal.ToDateTime(year, month, day, 0, 0, 0, 0);
        }

        public static List<MonthDayCell> BuildShamsiMonthGrid(
            int shamsiYear,
            int shamsiMonth,
            DateTime todayReference,
            DateTime selectedDate,
            int hijriAdjustment)
        {
            List<MonthDayCell> cells = new List<MonthDayCell>(42);
            DateTime firstOfMonth = PersianCal.ToDateTime(shamsiYear, shamsiMonth, 1, 0, 0, 0, 0);
            int startOffset = GetPersianDayOfWeekIndex(firstOfMonth.DayOfWeek);
            DateTime gridStart = firstOfMonth.AddDays(-startOffset);

            for (int i = 0; i < 42; i++)
            {
                DateTime current = gridStart.AddDays(i);
                CalendarDateInfo info = FromGregorian(current, todayReference, hijriAdjustment);

                MonthDayCell cell = new MonthDayCell();
                cell.DateInfo = info;
                cell.IsCurrentMonth = (info.ShamsiYear == shamsiYear && info.ShamsiMonth == shamsiMonth);
                cell.IsToday = (current.Date == todayReference.Date);
                cell.IsSelected = (current.Date == selectedDate.Date);
                cell.IsFriday = info.IsFriday;
                cell.IsHoliday = info.IsFriday;
                cells.Add(cell);
            }

            return cells;
        }

        public static string GetMonthSpanCaption(int shamsiYear, int shamsiMonth, int hijriAdjustment)
        {
            int daysInMonth = PersianCal.GetDaysInMonth(shamsiYear, shamsiMonth);
            DateTime start = PersianCal.ToDateTime(shamsiYear, shamsiMonth, 1, 0, 0, 0, 0);
            DateTime end = PersianCal.ToDateTime(shamsiYear, shamsiMonth, daysInMonth, 0, 0, 0, 0);

            HijriCal.HijriAdjustment = hijriAdjustment;
            int qm1 = HijriCal.GetMonth(start);
            int qm2 = HijriCal.GetMonth(end);
            int qy1 = HijriCal.GetYear(start);
            int qy2 = HijriCal.GetYear(end);

            string qSpan = (qm1 == qm2)
                ? string.Format("{0} {1}", QamariMonths[qm1 - 1], ToPersianDigits(qy1))
                : (qy1 == qy2
                    ? string.Format("{0} - {1} {2}", QamariMonths[qm1 - 1], QamariMonths[qm2 - 1], ToPersianDigits(qy1))
                    : string.Format("{0} {1} - {2} {3}", QamariMonths[qm1 - 1], ToPersianDigits(qy1), QamariMonths[qm2 - 1], ToPersianDigits(qy2)));

            string mSpan = (start.Month == end.Month)
                ? string.Format("{0} {1}", MiladiMonthsEn[start.Month - 1], start.Year)
                : (start.Year == end.Year
                    ? string.Format("{0} - {1} {2}", MiladiMonthsEn[start.Month - 1], MiladiMonthsEn[end.Month - 1], start.Year)
                    : string.Format("{0} {1} - {2} {3}", MiladiMonthsEn[start.Month - 1], start.Year, MiladiMonthsEn[end.Month - 1], end.Year));

            return string.Format("{0}   •   {1}", qSpan, mSpan);
        }

        public static string ToPersianDigits(int value)
        {
            return ToPersianDigits(value.ToString(CultureInfo.InvariantCulture));
        }

        public static string ToPersianDigits(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c >= '0' && c <= '9')
                {
                    sb.Append((char)('\u06F0' + (c - '0')));
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
