namespace Core.Dtos.WorkoutPlanRecording
{
    // A deload week of the plan's rule, with what the trainer wrote for it.
    public class WorkoutPlanDeloadWeekDto
    {
        public int WeekNumber { get; set; }

        // Blank when the trainer wrote nothing; the client then shows a line of its own.
        public string Message { get; set; } = string.Empty;
    }
}
