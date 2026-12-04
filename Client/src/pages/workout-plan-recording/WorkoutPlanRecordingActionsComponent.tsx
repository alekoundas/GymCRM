import { useCallback, useEffect, useRef, useState } from "react";
import { Button } from "primereact/button";
import { Dialog } from "primereact/dialog";
import { InputSwitch, InputSwitchChangeEvent } from "primereact/inputswitch";
import { Message } from "primereact/message";
import { Tag } from "primereact/tag";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";
import { TokenService } from "../../services/TokenService";
import { LocalStorageService } from "../../services/LocalStorageService";
import { WorkoutPlanStartScenario } from "../../enum/WorkoutPlanStartScenario";
import { WorkoutPlanStartContextDto } from "../../model/entities/workout-plan-recording/WorkoutPlanStartContextDto";
import { WorkoutPlanDeloadWeekDto } from "../../model/entities/workout-plan-recording/WorkoutPlanDeloadWeekDto";
import { WorkoutPlanRecordingDto } from "../../model/entities/workout-plan-recording/WorkoutPlanRecordingDto";
import {
  playDeloadSound,
  playHourSound,
  unlockSound,
  unlockSoundOnTaps,
} from "../../services/SoundService";
import { formatDuration } from "./WorkoutPlanRecordingGridComponent";
import WorkoutPlanDeloadComponent, {
  WorkoutPlanDeloadTagComponent,
} from "./WorkoutPlanDeloadComponent";
import WorkoutPlanFeedbackDialogComponent from "./WorkoutPlanFeedbackDialogComponent";

// The rule's deload week with this number, if the rule marks it as one.
const deloadWeekOf = (
  startContext: WorkoutPlanStartContextDto | null,
  weekNumber: number | undefined,
): WorkoutPlanDeloadWeekDto | undefined =>
  startContext?.deloadWeeks?.find((x) => x.weekNumber === weekNumber);

// The timer reading that brings the 1-hour sound and message.
const HOUR_SECONDS = 60 * 60;

// Keeping the screen on needs a recent browser and an https page, which the live site
// is. Where it can't be done, the switch is left out rather than shown doing nothing.
const canKeepScreenOn = "wakeLock" in navigator;

// How many workouts' alerts this device remembers. A workout runs three hours at most,
// so only the last one or two still matter.
const HOUR_ALERTS_KEPT = 20;

interface IField {
  workoutPlanId: number;
  // Bumped by the page every time the plan is re-read, so setting a rule refreshes
  // the bar. The plan fields themselves are no good as a signal - the edit dialog
  // writes them to the store while typing, long before the server knows about them.
  planVersion?: number;
  // On the admin page the timer is driven for the member, by someone allowed to see
  // every member's recordings. The recording still belongs to the member.
  isAdminPage: boolean;
  // Who the workout is recorded for, shown to the admin in the Start dialog and in the
  // questions after Stop.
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

  // Remembered on this device, like the theme.
  const [keepScreenOn, setKeepScreenOn] = useState<boolean>(() =>
    LocalStorageService.getKeepScreenOn(),
  );
  // The device said no, as Android does in battery saver. The switch stays on and
  // the screen is asked again on the next tap and on coming back to the page.
  const [isScreenOnRefused, setScreenOnRefused] = useState(false);
  // The workout whose 1-hour message is showing, until it is closed.
  const [hourAlertRecordingId, setHourAlertRecordingId] = useState<number | null>(null);
  // The workout just stopped, while the dialog asks about it.
  const [feedbackRecording, setFeedbackRecording] =
    useState<WorkoutPlanRecordingDto | null>(null);

  const intervalRef = useRef<number | undefined>(undefined);

  // True from the moment the page is hidden until the server answers again. Meanwhile
  // the timer counts on from the old start, even for a workout that lapsed while the
  // phone was put away, so the 1-hour alert waits for that answer.
  const isTimerUnconfirmedRef = useRef(false);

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
    // An answer that comes while the page is hidden goes stale just the same.
    isTimerUnconfirmedRef.current = document.visibilityState !== "visible";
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
      if (document.visibilityState !== "visible") {
        isTimerUnconfirmedRef.current = true;
        return;
      }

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

  const runningRecordingId =
    startContext?.scenario === WorkoutPlanStartScenario.Running
      ? startContext.runningRecording?.id
      : undefined;

  // While a workout runs, every tap keeps sound allowed for the 1-hour alert. Start
  // allows it too, but a page reloaded since then needs a tap of its own.
  useEffect(() => {
    if (!runningRecordingId) return;
    return unlockSoundOnTaps();
  }, [runningRecordingId]);

  // The 1-hour sound and message, once per workout on this device. Only on a page that
  // is on screen: one that was hidden at the hour gives them when the member comes
  // back and the server says the workout is still running. The message is kept until
  // closed, so a phone that reloads the page on the way back still shows it.
  useEffect(() => {
    if (!runningRecordingId || elapsedSeconds < HOUR_SECONDS) return;
    if (document.visibilityState !== "visible" || isTimerUnconfirmedRef.current) return;
    if (hourAlertRecordingId === runningRecordingId) return;

    const alerts = LocalStorageService.getHourAlerts();
    const alert = alerts.find((x) => x.recordingId === runningRecordingId);
    if (alert?.isClosed) return;

    if (!alert) {
      LocalStorageService.setHourAlerts(
        [...alerts, { recordingId: runningRecordingId, isClosed: false }].slice(
          -HOUR_ALERTS_KEPT,
        ),
      );
      playHourSound();
    }
    setHourAlertRecordingId(runningRecordingId);
  }, [runningRecordingId, elapsedSeconds, startContext, hourAlertRecordingId]);

  const onHourAlertClose = () => {
    LocalStorageService.setHourAlerts(
      LocalStorageService.getHourAlerts().map((x) =>
        x.recordingId === hourAlertRecordingId ? { ...x, isClosed: true } : x,
      ),
    );
    setHourAlertRecordingId(null);
  };

  // Keeps the screen on while the workout runs, if the member turned it on. The browser
  // lets go whenever the page is hidden, so it is asked again on coming back, and on
  // a tap for a browser that wants one.
  useEffect(() => {
    if (!runningRecordingId || !keepScreenOn || !canKeepScreenOn) return;

    let lock: WakeLockSentinel | undefined;
    let isAsking = false;
    let isStopped = false;

    const ask = async () => {
      if (isStopped || isAsking || document.visibilityState !== "visible") return;
      if (lock && !lock.released) return;

      isAsking = true;
      try {
        const granted = await navigator.wakeLock.request("screen");
        if (isStopped) {
          await granted.release();
        } else {
          lock = granted;
          setScreenOnRefused(false);
        }
      } catch {
        if (!isStopped) setScreenOnRefused(true);
      } finally {
        isAsking = false;
      }
    };

    const askAgain = () => void ask();
    askAgain();
    document.addEventListener("visibilitychange", askAgain);
    window.addEventListener("click", askAgain, true);

    return () => {
      isStopped = true;
      document.removeEventListener("visibilitychange", askAgain);
      window.removeEventListener("click", askAgain, true);
      lock?.release().catch(() => undefined);
      setScreenOnRefused(false);
    };
  }, [runningRecordingId, keepScreenOn]);

  const onKeepScreenOnChange = (e: InputSwitchChangeEvent) => {
    const value = !!e.value;
    setKeepScreenOn(value);
    LocalStorageService.setKeepScreenOn(value);
  };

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
    // no longer counts it as the member's doing. Every workout needs it, for the
    // 1-hour sound, and a deload week also for the sound right after Start.
    const isDeload = !!deloadWeekOf(startContext, weekNumber);
    unlockSound();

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
    const stopped = await apiService.stopWorkoutPlanRecording(recordingId);
    setBusy(false);

    // The questions follow every Stop pressed here: the member's own, or an admin's who
    // stopped it for the member at the desk, and answers for them or skips. Whoever may
    // stop a workout may answer for it.
    if (stopped) setFeedbackRecording(stopped);

    // Also refreshed when Stop fails, which is usually because the other
    // device stopped it already.
    await loadStartContext();
    if (onChanged) onChanged();
  };

  // Outside the bar, so it stays open whatever the bar shows after Stop.
  const feedbackDialog = (
    <WorkoutPlanFeedbackDialogComponent
      recording={feedbackRecording}
      memberName={memberName}
      onClose={() => setFeedbackRecording(null)}
    />
  );

  if (!startContext) return feedbackDialog;

  const scenario = startContext.scenario;
  const isRunning = scenario === WorkoutPlanStartScenario.Running;

  // The 1-hour message fades in, unless the phone asks for less motion. A plain fade:
  // sliding in would pass over whatever sits above the bar.
  const isMotionReduced =
    window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;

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
        {/* In the bar, so it stays in view however far down the member has scrolled.
            It stays until closed or until the workout is finished. */}
        {isRunning && hourAlertRecordingId === runningRecordingId && (
          <Message
            severity="info"
            className={
              "w-full mb-3 py-2" +
              (isMotionReduced ? "" : " fadein animation-duration-500")
            }
            content={
              <div className="flex align-items-center gap-2 w-full">
                <i className="pi pi-stopwatch text-xl flex-none" />
                <span className="flex-1 font-semibold">{t("1 hour of training")}</span>
                <Button
                  icon="pi pi-times"
                  rounded
                  text
                  severity="secondary"
                  className="flex-none"
                  aria-label={t("Close")}
                  onClick={onHourAlertClose}
                />
              </div>
            }
          />
        )}
        {renderActions()}
        {/* Its own row across the bar. Beside the timer, a narrow column left the
            label one word per line. */}
        {isRunning && canKeepScreenOn && (
          <div className="flex align-items-center gap-2 mt-2">
            <InputSwitch
              inputId="keepScreenOn"
              className="flex-none"
              checked={keepScreenOn}
              onChange={onKeepScreenOnChange}
            />
            <label
              htmlFor="keepScreenOn"
              className="text-sm text-color-secondary cursor-pointer"
            >
              {t("Keep screen on")}
            </label>
          </div>
        )}
        {isRunning && keepScreenOn && isScreenOnRefused && (
          <div className="flex align-items-start gap-2 mt-1 text-xs text-color-secondary">
            <i className="pi pi-exclamation-triangle text-xs mt-1" />
            <span>
              {t("The device did not allow it, for example in battery saver")}
            </span>
          </div>
        )}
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

      {feedbackDialog}
    </>
  );
}
