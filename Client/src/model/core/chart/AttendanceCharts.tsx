// The attendance panels on the administrator's home page, worked out for each period
// the page offers so switching between them asks the server for nothing.

export interface AttendanceSlotDto {
  // 0 is Sunday, as the server's DayOfWeek counts.
  dayOfWeek: number;
  // The clock the sessions start at, as plain numbers: a date would arrive shifted to UTC.
  hour: number;
  minute: number;
  count: number;
}

// The api leaves out whatever is null, so those come as missing.
export interface AttendanceTrainGroupDto {
  // Missing for a group since deleted, or a session written in by hand.
  trainGroupId?: number;
  title: string;
  // Missing for a session written in by hand with no time.
  hour?: number;
  minute?: number;
  trainerFullName: string;
  // Missing when the group has no category, or is gone.
  categoryId?: number;
  categoryColor: string;
  count: number;
}

export interface AttendancePeriodDto {
  // Days back from today, today included.
  days: number;
  // Every attendance in the period, those the week has no place for included.
  total: number;
  // Only the day and time pairs that have any.
  slots: AttendanceSlotDto[];
  // The best attended first.
  topTrainGroups: AttendanceTrainGroupDto[];
}

export interface AttendanceChartsDto {
  periods: AttendancePeriodDto[];
}
