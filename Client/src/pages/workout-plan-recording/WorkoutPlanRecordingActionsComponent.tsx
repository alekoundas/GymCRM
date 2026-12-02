import { useCallback, useEffect, useRef, useState } from "react";
import { Button } from "primereact/button";
import { Dialog } from "primereact/dialog";
import { Message } from "primereact/message";
import { Tag } from "primereact/tag";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";
import { TokenService } from "../../services/TokenService";
import { WorkoutPlanStartScenario } from "../../enum/WorkoutPlanStartScenario";
import { WorkoutPlanStartContextDto } from "../../model/entities/workout-plan-recording/WorkoutPlanStartContextDto";
import { WorkoutPlanDeloadWeekDto } from "../../model/entities/workout-plan-recording/WorkoutPlanDeloadWeekDto";
import { playDeloadSound, unlockSound } from "../../services/SoundService";
import { formatDuration } from "./WorkoutPlanRecordingGridComponent";
import WorkoutPlanDeloadComponent, {
  WorkoutPlanDeloadTagComponent,
} from "./WorkoutPlanDeloadComponent";

// The rule's deload week with this number, if the rule marks it as one.
const deloadWeekOf = (
  startContext: WorkoutPlanStartContextDto | null,
  weekNumber: number | undefined,
): WorkoutPlanDeloadWeekDto | undefined =>
  startContext?.deloadWeeks?.find((x) => x.weekNumber === weekNumber);

interface IField {
  workoutPlanId: number;
  // Bumped by the page every time the plan is re-read, so setting a rule refreshes
  // the bar. The plan fields themselves are no good as a signal - the edit dialog
  // writes them to the store while typing, long before the server knows about them.
  planVersion?: number;
  // On the admin page the timer is driven for the member, by someone allowed to see
  // every member's recordings. The recording still belongs to the member.
  isAdminPage: boolean;
  // Who the workout is recorded for, shown to the admin in the Start dialog.
  memberName?: string;
  onChanged?: () => void;
  // The deload week being trained right now, or null. The page pins it at the top.
  onRunningDeloadWeekChange?: (deloadWeek: WorkoutPlanDeloadWeekDto | null) => void;
}

export default function WorkoutPlanRecordingActionsComponent({
  workoutPlanId,
  planVersion,
  isAdminPage,
  memberName,
  onChanged,
  onRunningDeloadWeekChange,
}: IField) {
  const { t } = useTranslator();
  const apiService = useApiService();

  const [startContext, setStartContext] =
    useState<WorkoutPlanStartContextDto | null>(null);
  const [elapsedSeconds, setElapsedSeconds] = useState<number>(0);
  const [isDialogVisible, setDialogVisibility] = useState(false);
  const [selectedWeek, setSelectedWeek] = useState<number>(1);
  const [isBusy, setBusy] = useState(false);

  const intervalRef = useRef<number | undefined>(undefined);

  // When the running recording started, in this device's clock. The timer is worked
  // out from this rather than counted up, because a phone with its screen off stops
  // firing intervals and every tick missed that way would be lost for good.
  const startedAtRef = useRef<number>(Date.now());

  // The server shows the timer to the plan's member, or on the admin page to someone
  // allowed to see every member's recordings. Anyone else there would only get an
  // error, so the bar is left out for them.
  const canSeeTimer =
    !isAdminPage ||
    TokenService.isUserAllowed("WorkoutPlanRecordingsAdmin_View");

  const canDriveTimer =
    canSeeTimer && TokenService.isUserAllowed("WorkoutPlanRecordings_Add");

  const loadStartContext = useCallback(async () => {
    const response = await apiService.getWorkoutPlanStartContext(workoutPlanId);
    setStartContext(response);
    // The server sends elapsed seconds, so a page reload, a new login or another
    // device all pick the timer up where it actually is.
    const elapsed = response?.runningRecording?.elapsedSeconds ?? 0;
    startedAtRef.current = Date.now() - elapsed * 1000;
    setElapsedSeconds(elapsed);
    setSelectedWeek(response?.currentWeek ?? response?.nextWeek ?? 1);
    return response;
  }, [apiService, workoutPlanId]);

  useEffect(() => {
    if (workoutPlanId && canSeeTimer) loadStartContext();
  }, [workoutPlanId, planVersion, canSeeTimer]);

  // Ticks locally between refreshes; the server value stays the source of truth.
  useEffect(() => {
    if (startContext?.scenario !== WorkoutPlanStartScenario.Running) {
      if (intervalRef.current) window.clearInterval(intervalRef.current);
      return;
    }

    // Read off the clock, not added up. However many ticks the phone skips while it
    // sleeps, the next one still shows the right number.
    intervalRef.current = window.setInterval(
      () => setElapsedSeconds(Math.floor((Date.now() - startedAtRef.current) / 1000)),
      1000,
    );

    return () => {
      if (intervalRef.current) window.clearInterval(intervalRef.current);
    };
  }, [startContext?.scenario]);

  // Coming back to the page corrects the timer at once instead of waiting for a tick,
  // and asks the server again - which is also how a recording that lapsed while the
  // phone was away gets noticed. This is the page reload members were being told to do.
  useEffect(() => {
    if (startContext?.scenario !== WorkoutPlanStartScenario.Running) return;

    const onVisibilityChange = () => {
      if (document.visibilityState !== "visible") return;

      setElapsedSeconds(Math.floor((Date.now() - startedAtRef.current) / 1000));
      loadStartContext();
    };

    document.addEventListener("visibilitychange", onVisibilityChange);
    return () =>
      document.removeEventListener("visibilitychange", onVisibilityChange);
  }, [startContext?.scenario, loadStartContext]);

  const runningDeloadWeek =
    startContext?.scenario === WorkoutPlanStartScenario.Running
      ? deloadWeekOf(startContext, startContext.runningRecording?.weekNumber)
      : undefined;

  useEffect(() => {
    onRunningDeloadWeekChange?.(runningDeloadWeek ?? null);
    return () => onRunningDeloadWeekChange?.(null);
  }, [runningDeloadWeek?.weekNumber, runningDeloadWeek?.message]);

  // Two devices can now drive the same plan: the member's phone and the admin's
  // desk. So Start asks the server first, and a workout the other one started in
  // the meantime shows up as running instead of offering a second Start.
  const onStartClick = async () => {
    setBusy(true);
    const fresh = await loadStartContext();
    setBusy(false);

    if (!fresh || fresh.scenario === WorkoutPlanStartScenario.Running) return;

    setSelectedWeek(fresh.currentWeek ?? fresh.nextWeek);
    setDialogVisibility(true);
  };

  const onConfirmStart = async (weekNumber: number) => {
    // Sound is unlocked by the tap itself. Once the server has answered, the browser
    // no longer counts it as the member's doing.
    const isDeload = !!deloadWeekOf(startContext, weekNumber);
    if (isDeload) unlockSound();

    setBusy(true);
    const started = await apiService.startWorkoutPlanRecording(workoutPlanId, weekNumber);
    setBusy(false);

    if (started && isDeload) playDeloadSound();

    // On failure the error is already on screen. Either way the plan is shown as
    // it is now, rather than leaving the dialog open on what may no longer be true.
    setDialogVisibility(false);
    await loadStartContext();
    if (onChanged) onChanged();
  };

  const onStopClick = async () => {
    const recordingId = startContext?.runningRecording?.id;
    if (!recordingId) return;

    setBusy(true);
    await apiService.stopWorkoutPlanRecording(recordingId);
    setBusy(false);

    // Also refreshed when Stop fails, which is usually because the other
    // device stopped it already.
    await loadStartContext();
    if (onChanged) onChanged();
  };

  if (!startContext) return <></>;

  const scenario = startContext.scenario;
  const isRunning = scenario === WorkoutPlanStartScenario.Running;

  // The week the dialog's main button starts. When it is a deload week, the dialog
  // opens with the deload panel and the button says so.
  const mainWeek =
    scenario === WorkoutPlanStartScenario.UnderMax
      ? (startContext.currentWeek ?? 1)
      : scenario === WorkoutPlanStartScenario.AwayTooLong
        ? selectedWeek
        : startContext.nextWeek;
  const mainDeloadWeek = deloadWeekOf(startContext, mainWeek);

  //
  //          The action bar. It sticks to the bottom of the scroll so the
  //          timer stays reachable however far down the exercises you are.
  //
  const renderActions = () => {
    if (scenario === WorkoutPlanStartScenario.NoRule)
      return (
        <div className="flex align-items-center gap-2 text-sm text-color-secondary">
          <i className="pi pi-info-circle" />
          <span>{t("The trainer has not set a rule for this plan yet")}</span>
        </div>
      );

    if (isRunning)
      return (
        <div className="flex align-items-center justify-content-between gap-3">
          <div className="flex-1 min-w-0">
            {/* The dot stays with its label. In a narrow column the deload tag
                drops under them instead of squeezing the label. */}
            <div className="flex flex-wrap align-items-center gap-2">
              <span className="flex align-items-center gap-2">
                <span
                  className="border-circle bg-green-400 flex-none"
                  style={{ width: "0.5rem", height: "0.5rem" }}
                />
                <span className="text-xs uppercase text-color-secondary">
                  {t("In progress")}
                </span>
              </span>
              {runningDeloadWeek && <WorkoutPlanDeloadTagComponent />}
            </div>
            <div className="text-3xl font-semibold line-height-2">
              {formatDuration(elapsedSeconds)}
            </div>
          </div>

          {canDriveTimer ? (
            <Button
              label={t("Finish")}
              icon="pi pi-stop-circle"
              severity="danger"
              outlined
              size="large"
              disabled={isBusy}
              onClick={onStopClick}
            />
          ) : (
            <span className="text-xs text-color-secondary text-right">
              {t("Only the member can start and stop the timer")}
            </span>
          )}
        </div>
      );

    return (
      <Button
        label={t("Start workout")}
        icon="pi pi-play"
        className="w-full md:w-auto"
        size="large"
        disabled={!canDriveTimer || isBusy}
        onClick={onStartClick}
      />
    );
  };

  //
  //          The Start dialog, one branch per scenario
  //
  const renderDialogBody = () => {
    switch (scenario) {
      case WorkoutPlanStartScenario.FirstEver:
        return (
          <p className="m-0">
            {t("You have not started this plan yet")}.{" "}
            {t("It will start on week")} {startContext.nextWeek}.
          </p>
        );

      case WorkoutPlanStartScenario.UnderMax:
        return (
          <p className="m-0">
            {t("Recordings on this week")}:{" "}
            <strong>
              {startContext.recordingsOnCurrentWeek} / {startContext.maxRecordings}
            </strong>
          </p>
        );

      case WorkoutPlanStartScenario.AtMax:
        return (
          <p className="m-0">
            {t("You have used all recordings for this week")} (
            {startContext.maxRecordings}).
          </p>
        );

      case WorkoutPlanStartScenario.AwayTooLong:
        return (
          <div>
            <p className="mt-0">
              {t("Days since last recording")}:{" "}
              <strong>{startContext.daysSinceLastRecording}</strong>.{" "}
              {t("Choose where to continue from")}.
            </p>
            <div className="flex flex-wrap gap-2">
              {startContext.availableWeeks.map((week) => (
                <Button
                  key={week}
                  label={`${t("Week")} ${week}`}
                  outlined={week !== selectedWeek}
                  onClick={() => setSelectedWeek(week)}
                />
              ))}
            </div>
          </div>
        );

      case WorkoutPlanStartScenario.Orphaned:
        return (
          <p className="m-0">
            {t("The number of weeks changed so you start again from week 1")}.{" "}
            {t("Your old recordings stay as they are")}.
          </p>
        );

      default:
        return <></>;
    }
  };

  const renderDialogHeader = () => {
    switch (scenario) {
      case WorkoutPlanStartScenario.UnderMax:
        return t("Same week or next");
      case WorkoutPlanStartScenario.AtMax:
        return t("The week is complete");
      case WorkoutPlanStartScenario.AwayTooLong:
        return t("You have been away for too long");
      case WorkoutPlanStartScenario.Orphaned:
        return t("The rule changed");
      default:
        return t("Start workout");
    }
  };

  const renderDialogFooter = () => {
    const cancel = (
      <Button
        label={t("Cancel")}
        text
        disabled={isBusy}
        onClick={() => setDialogVisibility(false)}
      />
    );

    switch (scenario) {
      case WorkoutPlanStartScenario.UnderMax:
        return (
          <div className="flex flex-column gap-2">
            <Button
              label={
                mainDeloadWeek
                  ? t("Start deload workout")
                  : `${t("Stay on week")} ${startContext.currentWeek}`
              }
              icon="pi pi-play"
              disabled={isBusy}
              onClick={() => onConfirmStart(startContext.currentWeek ?? 1)}
            />
            {/* Starts at once, with no panel to read first, so a deload week is
                marked on the button itself. */}
            <Button
              label={`${t("Advance to week")} ${startContext.nextWeek}`}
              outlined
              disabled={isBusy}
              onClick={() => onConfirmStart(startContext.nextWeek)}
            >
              {deloadWeekOf(startContext, startContext.nextWeek) && (
                <WorkoutPlanDeloadTagComponent className="ml-2" />
              )}
            </Button>
            {cancel}
          </div>
        );

      case WorkoutPlanStartScenario.AwayTooLong:
        return (
          <div className="flex flex-column gap-2">
            <Button
              label={mainDeloadWeek ? t("Start deload workout") : t("Save and start")}
              icon="pi pi-play"
              disabled={isBusy}
              onClick={() => onConfirmStart(selectedWeek)}
            />
            {cancel}
          </div>
        );

      default:
        return (
          <div className="flex flex-column gap-2">
            <Button
              label={
                mainDeloadWeek
                  ? t("Start deload workout")
                  : `${t("Start on week")} ${startContext.nextWeek}`
              }
              icon="pi pi-play"
              disabled={isBusy}
              onClick={() => onConfirmStart(startContext.nextWeek)}
            />
            {cancel}
          </div>
        );
    }
  };

  return (
    <>
      <div className="sticky bottom-0 z-1 surface-card border-top-1 surface-border pt-3 mt-3">
        {renderActions()}
      </div>

      <Dialog
        header={renderDialogHeader()}
        visible={isDialogVisible}
        style={{ width: "min(92vw, 30rem)" }}
        footer={renderDialogFooter()}
        onHide={() => setDialogVisibility(false)}
      >
        {/* First thing in the dialog: the member reads it before choosing weights. */}
        {mainDeloadWeek && (
          <WorkoutPlanDeloadComponent
            weekNumber={mainDeloadWeek.weekNumber}
            message={mainDeloadWeek.message}
          />
        )}
        {/* The dialog speaks to the member, so the admin is told whose workout
            this is before the usual text. */}
        {isAdminPage && memberName && (
          <Message
            severity="info"
            className="w-full justify-content-start mb-3"
            text={`${t("The workout is recorded for the member")}: ${memberName}`}
          />
        )}
        {renderDialogBody()}
      </Dialog>
    </>
  );
}
