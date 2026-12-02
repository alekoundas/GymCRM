// Interface
export interface WorkoutPlanRuleWeekDto {
  id?: number;
  weekNumber: number;
  message: string;
  maxRecordings: number;
  isDeload: boolean;
  workoutPlanRuleId?: number;
}

// Class
export class WorkoutPlanRuleWeekDto implements WorkoutPlanRuleWeekDto {
  id?: number = undefined;
  weekNumber: number = 1;
  message: string = "";
  maxRecordings: number = 1;
  isDeload: boolean = false;
  workoutPlanRuleId?: number = undefined;
}
