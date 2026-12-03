import { UserDto } from "../user/UserDto";

// Interface
export interface WorkoutPlanRecordingDto {
  id?: number;
  startedOn: string;
  completedOn?: string;
  durationSeconds?: number;
  weekNumber: number;
  workoutPlanId?: number;
  workoutPlanTitle: string;
  // The member's answers after Stop, 1-20 and yes/no. Empty when there were none.
  tiredness?: number;
  hadProblem?: boolean;
  userId: string;
  user?: UserDto;
  isRunning: boolean;
  isIncomplete: boolean;
  // Server-computed. Never derive elapsed time from startedOn on the client.
  elapsedSeconds?: number;
  createdOn?: string;
}

// Class
export class WorkoutPlanRecordingDto implements WorkoutPlanRecordingDto {
  id?: number = undefined;
  startedOn: string = "";
  completedOn?: string = undefined;
  durationSeconds?: number = undefined;
  weekNumber: number = 0;
  workoutPlanId?: number = undefined;
  workoutPlanTitle: string = "";
  tiredness?: number = undefined;
  hadProblem?: boolean = undefined;
  userId: string = "";
  user?: UserDto = undefined;
  isRunning: boolean = false;
  isIncomplete: boolean = false;
  elapsedSeconds?: number = undefined;
  createdOn?: string = undefined;
}
