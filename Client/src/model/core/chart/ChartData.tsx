import { DailyEmailCount } from "./DailyEmailCount";
import { UserGrowth } from "./UserGrowth";
import { SubscriptionChartsDto } from "../../entities/subscription/SubscriptionChartsDto";
import { AttendanceChartsDto } from "./AttendanceCharts";

export interface ChartData {
  dailyEmails: DailyEmailCount[];
  availableEmails: number;
  userGrowth: UserGrowth[];
  // Absent for anybody without the subscriptions claim.
  subscriptions?: SubscriptionChartsDto;
  // Absent for anybody who may not read the attendances themselves.
  attendances?: AttendanceChartsDto;
}
