namespace Core.Dtos.Chart
{
    // The attendance panels on the administrator's home page: the same numbers worked
    // out over each period the page offers, so switching between them asks for nothing.
    public class AttendanceChartsDto
    {
        public List<AttendancePeriodDto> Periods { get; set; } = new List<AttendancePeriodDto>();
    }

    public class AttendancePeriodDto
    {
        // How many days back from today, today included.
        public int Days { get; set; }

        // Every attendance in the period, those the week below has no place for included.
        public int Total { get; set; }

        // When in the week people came: one entry for each day and starting time that has
        // any, the rest left out.
        public List<AttendanceSlotDto> Slots { get; set; } = new List<AttendanceSlotDto>();

        // The best attended first.
        public List<AttendanceTrainGroupDto> TopTrainGroups { get; set; } = new List<AttendanceTrainGroupDto>();
    }

    public class AttendanceSlotDto
    {
        // 0 is Sunday, as DayOfWeek counts.
        public int DayOfWeek { get; set; }

        // The clock the sessions start at, as plain numbers rather than a date: a date
        // goes through the converter that shifts it to UTC.
        public int Hour { get; set; }

        public int Minute { get; set; }

        public int Count { get; set; }
    }

    public class AttendanceTrainGroupDto
    {
        // Null for a group that has since been deleted, or a session written in by hand.
        public int? TrainGroupId { get; set; }

        public string Title { get; set; } = string.Empty;

        // When it starts, as above. Null for a session written in by hand with no time.
        public int? Hour { get; set; }

        public int? Minute { get; set; }

        public string TrainerFullName { get; set; } = string.Empty;

        // The group's category, for its colour. Null when it has none, or is gone.
        public int? CategoryId { get; set; }

        public string CategoryColor { get; set; } = string.Empty;

        public int Count { get; set; }
    }
}
