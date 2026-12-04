namespace Core.Dtos.Subscription
{
    // Everything the two panels on the administrator's home page need, in one call.
    public class SubscriptionChartsDto
    {
        // The lessons approved, added up three ways for the chart's week, month and year
        // switch - each oldest first, ending with the current one.
        public List<SubscriptionWeekDto> WeeklyApproved { get; set; } = new List<SubscriptionWeekDto>();

        public List<SubscriptionMonthDto> MonthlyApproved { get; set; } = new List<SubscriptionMonthDto>();

        public List<SubscriptionYearDto> YearlyApproved { get; set; } = new List<SubscriptionYearDto>();

        public List<SubscriptionBucketDto> Buckets { get; set; } = new List<SubscriptionBucketDto>();

        // The members furthest into the red, worst first.
        public List<SubscriptionDebtorDto> TopDebtors { get; set; } = new List<SubscriptionDebtorDto>();

        // Requests nobody has answered yet, the ones kept waiting longest first.
        public List<SubscriptionPendingRequestDto> OldestPendingRequests { get; set; } = new List<SubscriptionPendingRequestDto>();
    }

    public class SubscriptionMonthDto
    {
        // Year and month as plain numbers rather than a date. A DateTime would go
        // through the converter that shifts it to UTC, and a month boundary landing at
        // 21:00 the evening before reads as the previous month in the wrong timezone.
        public int Year { get; set; }

        public int Month { get; set; }

        public int Amount { get; set; }
    }

    public class SubscriptionWeekDto
    {
        // The Monday the week starts on, as plain numbers for the same reason as a month.
        public int Year { get; set; }

        public int Month { get; set; }

        public int Day { get; set; }

        public int Amount { get; set; }
    }

    public class SubscriptionYearDto
    {
        public int Year { get; set; }

        public int Amount { get; set; }
    }

    public class SubscriptionBucketDto
    {
        // Which band this is - the client turns it into a label, so no text travels.
        public string Key { get; set; } = string.Empty;

        public int Count { get; set; }
    }

    public class SubscriptionPendingRequestDto
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public int RequestedAmount { get; set; }

        // How long it has been waiting. Sent as a count of days rather than a date so
        // no timezone gets a say in whether it reads as one day or two.
        public int WaitingDays { get; set; }
    }

    public class SubscriptionDebtorDto
    {
        public string UserId { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public int Balance { get; set; }
    }
}
