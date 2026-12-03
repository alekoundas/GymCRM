import { useCallback } from "react";
import { useNavigate } from "react-router-dom";
import { useAuth } from "../contexts/AuthContext";
import { useToast } from "../contexts/ToastContext";
import { DataTableDto } from "../model/datatable/DataTableDto";
import { UserPasswordChangeDto } from "../model/entities/user/UserPasswordChangeDto";
import { UserLoginRequestDto } from "../model/entities/user/UserLoginRequestDto";
import { UserRefreshTokenDto } from "../model/entities/user/UserRefreshTokenDto";
import { UserRegisterDto } from "../model/entities/user/UserRegisterDto";
import { SubscriptionDto } from "../model/entities/subscription/SubscriptionDto";
import { SubscriptionAddDto } from "../model/entities/subscription/SubscriptionAddDto";
import { SubscriptionDecideDto } from "../model/entities/subscription/SubscriptionDecideDto";
import { LookupDto } from "../model/lookup/LookupDto";
import { WorkoutPlanStartContextDto } from "../model/entities/workout-plan-recording/WorkoutPlanStartContextDto";
import { WorkoutPlanRecordingDto } from "../model/entities/workout-plan-recording/WorkoutPlanRecordingDto";
import { TimeSlotRequestDto } from "../model/TimeSlotRequestDto";
import { TimeSlotResponseDto } from "../model/TimeSlotResponseDto";
import { LocalStorageService } from "./LocalStorageService";
import { TokenService } from "./TokenService";
import { UserPasswordResetDto } from "../model/entities/user/UserPasswordResetDto";
import { UserPasswordForgotDto } from "../model/entities/user/UserPasswordForgotDto";
import { AutoCompleteDto } from "../model/core/auto-complete/AutoCompleteDto";
import { MailSendDto } from "../model/entities/mail/MailSendDto";
import { ChartData } from "../model/core/chart/ChartData";
import {
  QuestionnaireAnswerDto,
  QuestionnaireDto,
  QuestionnaireQuestionDto,
} from "../model/entities/questionnaire/QuestionnaireDto";
import {
  TrainGroupParticipantBookDto,
  TrainGroupParticipantBookingDto,
  TrainGroupParticipantRemoveDto,
} from "../model/entities/train-group-participant/TrainGroupParticipantBookingDto";
import { ApiResponseDto } from "../model/core/api-response/ApiResponseDto";
import { UserLoginResponseDto } from "../model/entities/user/UserLoginResponseDto";
import { useTranslator } from "./TranslatorService";

const BASE_URL = "/api/";
const TOKEN_EXPIRATION_MS = 604800 * 1000; // 7 days
const refreshPromiseRef = { current: null as Promise<boolean> | null };
export const useApiService = () => {
  const { t } = useTranslator();
  const { showSuccess, showInfo, showWarn, showError } = useToast();
  // Renamed on the way in: this only flips the flag the header reads, it clears nothing.
  const { logout: setLoggedOut } = useAuth();
  const navigate = useNavigate();

  const buildUrl = useCallback(
    (
      controller: string,
      endpoint: string = "",
      id?: number | string,
    ): string => {
      let url = `${BASE_URL}${controller}`;
      if (id) url += `/${id}`;
      if (endpoint) url += `/${endpoint}`;
      return url;
    },
    [],
  );

  const showMessages = useCallback(
    (messages: Record<string, string[]> | undefined, isSuccess: boolean) => {
      if (!messages) return;
      const allMessages = Object.values(messages).flat();
      allMessages.forEach((msg) =>
        isSuccess ? showSuccess(msg) : showError(msg),
      );
    },
    [showSuccess, showError],
  );

  // Clearing the tokens was never enough on its own. Whether somebody is signed in is
  // held in context and read by the header, and nothing was telling it - so the session
  // ended underneath a page that still offered Logout and stayed where it was. Ending it
  // happens in one place now: tokens cleared, the context told, and the browser sent to
  // the login screen.
  const endExpiredSession = useCallback(() => {
    TokenService.logout();
    setLoggedOut();

    if (!window.location.pathname.startsWith("/users/login")) {
      navigate("/users/login", { replace: true });
    }
  }, [setLoggedOut, navigate]);

  const refreshUserToken = useCallback(async (): Promise<boolean> => {
    if (refreshPromiseRef.current) {
      console.log("Reusing existing token refresh promise.");
      return refreshPromiseRef.current;
    }

    refreshPromiseRef.current = (async () => {
      try {
        const url = buildUrl("Auth", "refreshToken");
        const refreshTokenDto = TokenService.getUserRefreshTokenDto();
        const token = refreshTokenDto.accessToken;
        const refreshToken = refreshTokenDto.refreshToken;

        if (!token || !refreshToken) {
          showError(t("Please log in again."));
          endExpiredSession();
          return false;
        }

        const response = await apiFetch<
          UserRefreshTokenDto,
          UserRefreshTokenDto
        >(url, "POST", refreshTokenDto);
        if (!response || !response.data) {
          showMessages(response?.messages, false);
          endExpiredSession();
          return false;
        }

        const expireDate = new Date(Date.now() + TOKEN_EXPIRATION_MS);
        TokenService.setAccessToken(response.data.accessToken);
        TokenService.setRefreshToken(response.data.refreshToken);
        TokenService.setRefreshTokenExpireDate(expireDate.toISOString());
        console.log(
          "Token refresh successful, new expiration:",
          expireDate.toISOString(),
        );
        // showSuccess("Token refreshed successfully!");
        return true;
      } catch (error) {
        console.error("Unexpected error during token refresh:", error);
        showError(t("Please log in again."));
        endExpiredSession();
        return false;
      } finally {
        refreshPromiseRef.current = null;
      }
    })();

    return refreshPromiseRef.current;
  }, [buildUrl, showError, showSuccess, showMessages, endExpiredSession]);

  const handle401 = useCallback(
    async <TRequest, TResponse>(
      url: string,
      method: string,
      token: string | null | undefined,
      data?: TRequest,
    ): Promise<ApiResponseDto<TResponse> | null> => {
      if (TokenService.isRefreshTokenExpired()) {
        showWarn(t("Please log in again."));
        endExpiredSession();
        return null;
      }

      // showInfo("Token expired. Attempting to renew.");
      const isSuccess = await refreshUserToken();
      if (isSuccess) {
        // showInfo("Token renewed.");
        return apiFetch(url, method, data);
      }
      console.warn(t("Token refresh failed."));
      return null;
    },
    [showWarn, showInfo, refreshUserToken, endExpiredSession],
  );

  const apiFetch = useCallback(
    async <TRequest, TResponse>(
      url: string,
      method: string,
      data?: TRequest,
      retries = 1,
    ): Promise<ApiResponseDto<TResponse> | null> => {
      const token = LocalStorageService.getAccessToken();
      const language = LocalStorageService.getLanguage();
      const controller = new AbortController();
      const timeoutId = setTimeout(() => controller.abort(), 10000);

      try {
        const response = await fetch(url, {
          method,
          headers: {
            "Content-Type": "application/json",
            Authorization: `Bearer ${token}`,
            "Accept-Language": language ?? "",
          },
          credentials: "include",
          body: data ? JSON.stringify(data) : undefined,
          signal: controller.signal,
        });

        clearTimeout(timeoutId);

        if (response.status === 401) {
          return handle401(url, method, token, data);
        }

        if (response.status === 400) {
          const result = (await response.json()) as ApiResponseDto<TResponse>;
          showMessages(result.messages, false);
          return null;
        }

        if (response.ok) {
          return (await response.json()) as ApiResponseDto<TResponse>;
        }

        if (response.status >= 500 && retries > 0) {
          await new Promise((resolve) => setTimeout(resolve, 1000));
          return apiFetch(url, method, data, retries - 1);
        }

        showError(t("API call failed with status ") + response.status);
        return null;
      } catch (error) {
        clearTimeout(timeoutId);
        if (error instanceof DOMException && error.name === "AbortError") {
          showError(t("Request timed out."));
          return null;
        }
        if (error instanceof TypeError && retries > 0) {
          await new Promise((resolve) => setTimeout(resolve, 1000));
          return apiFetch(url, method, data, retries - 1);
        }
        showError(t("Network or unexpected error during API call."));
        console.error(error);
        return null;
      }
    },
    [handle401, showError, showMessages],
  );

  const apiRequest = useCallback(
    async <TRequest, TResponse>(
      url: string,
      method: string,
      data?: TRequest,
    ): Promise<TResponse | null> => {
      const response = await apiFetch<TRequest, TResponse>(url, method, data);
      if (!response || !response.isSucceed) {
        showMessages(response?.messages, false);
        return null;
      }
      showMessages(response.messages, true);
      return response.data ?? null;
    },
    [apiFetch, showMessages],
  );

  const get = useCallback(
    async <TEntity,>(
      controller: string,
      id: number | string,
    ): Promise<TEntity | null> => {
      const url = buildUrl(controller, "", id);
      return apiRequest<TEntity, TEntity>(url, "GET");
    },
    [buildUrl, apiRequest],
  );

  const getDataLookup = useCallback(
    async (controller: string, data: LookupDto): Promise<LookupDto | null> => {
      const url = buildUrl(controller, "Lookup");
      return apiRequest<LookupDto, LookupDto>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  // The three subscription endpoints are separate on purpose: the one a member can
  // reach never decides a status or an amount.
  const addSubscription = useCallback(
    async (data: SubscriptionAddDto): Promise<SubscriptionDto | null> => {
      const url = buildUrl("Subscriptions", "Add");
      return apiRequest<SubscriptionAddDto, SubscriptionDto>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  const requestSubscription = useCallback(
    async (requestedAmount: number, memberComment: string): Promise<SubscriptionDto | null> => {
      const url = buildUrl("Subscriptions", "Request");
      return apiRequest<{ requestedAmount: number; memberComment: string }, SubscriptionDto>(
        url,
        "POST",
        { requestedAmount, memberComment },
      );
    },
    [buildUrl, apiRequest],
  );

  const decideSubscription = useCallback(
    async (data: SubscriptionDecideDto): Promise<SubscriptionDto | null> => {
      const url = buildUrl("Subscriptions", "Decide");
      return apiRequest<SubscriptionDecideDto, SubscriptionDto>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  const removeSubscription = useCallback(
    async (id: number, notifyUser: boolean): Promise<boolean | null> => {
      const url = buildUrl("Subscriptions", "Remove");
      return apiRequest<{ id: number; notifyUser: boolean }, boolean>(url, "POST", {
        id,
        notifyUser,
      });
    },
    [buildUrl, apiRequest],
  );

  // Without a userId this is the caller's own balance. Passing one is how the
  // profile page asks after a member, and the server insists on the admin claim.
  const getSubscriptionBalance = useCallback(
    async (userId?: string): Promise<number | null> => {
      const url = buildUrl("Subscriptions", userId ? `Balance?userId=${userId}` : "Balance");
      return apiRequest<undefined, number>(url, "GET");
    },
    [buildUrl, apiRequest],
  );

  // The one-off that puts everybody who was already training on nought. Safe to
  // call twice - the server leaves anybody who already holds credits alone.
  const seedInitialSubscriptionBalances = useCallback(
    async (): Promise<number | null> => {
      const url = buildUrl("Subscriptions", "SeedInitialBalances");
      return apiRequest<undefined, number>(url, "POST");
    },
    [buildUrl, apiRequest],
  );

  const getWorkoutPlanStartContext = useCallback(
    async (workoutPlanId: number): Promise<WorkoutPlanStartContextDto | null> => {
      const url = buildUrl("WorkoutPlanRecordings", `StartContext/${workoutPlanId}`);
      return apiRequest<undefined, WorkoutPlanStartContextDto>(url, "GET");
    },
    [buildUrl, apiRequest],
  );

  const startWorkoutPlanRecording = useCallback(
    async (
      workoutPlanId: number,
      weekNumber: number,
    ): Promise<WorkoutPlanRecordingDto | null> => {
      const url = buildUrl("WorkoutPlanRecordings", "Start");
      return apiRequest<
        { workoutPlanId: number; weekNumber: number },
        WorkoutPlanRecordingDto
      >(url, "POST", { workoutPlanId, weekNumber });
    },
    [buildUrl, apiRequest],
  );

  const stopWorkoutPlanRecording = useCallback(
    async (recordingId: number): Promise<WorkoutPlanRecordingDto | null> => {
      const url = buildUrl("WorkoutPlanRecordings", `Stop/${recordingId}`);
      return apiRequest<undefined, WorkoutPlanRecordingDto>(url, "POST");
    },
    [buildUrl, apiRequest],
  );

  // The answers in the dialog after Stop. A problem's text is added to the end of the
  // member's medical history by the server, under the workout's day and plan.
  const saveWorkoutPlanFeedback = useCallback(
    async (
      recordingId: number,
      tiredness: number,
      problem?: string,
    ): Promise<WorkoutPlanRecordingDto | null> => {
      const url = buildUrl("WorkoutPlanRecordings", `Feedback/${recordingId}`);
      return apiRequest<
        { tiredness: number; problem?: string },
        WorkoutPlanRecordingDto
      >(url, "POST", { tiredness, problem });
    },
    [buildUrl, apiRequest],
  );

  const getDataAutoComplete = useCallback(
    async <TEntity,>(
      controller: string,
      data: AutoCompleteDto<TEntity>,
    ): Promise<AutoCompleteDto<TEntity> | null> => {
      const url = buildUrl(controller, "AutoComplete");
      return apiRequest<AutoCompleteDto<TEntity>, AutoCompleteDto<TEntity>>(
        url,
        "POST",
        data,
      );
    },
    [buildUrl, apiRequest],
  );

  const getDataGrid = useCallback(
    async <TEntity,>(
      controller: string,
      data: DataTableDto<TEntity>,
    ): Promise<DataTableDto<TEntity> | null> => {
      const url = buildUrl(controller, "GetDataTable");
      return apiRequest<DataTableDto<TEntity>, DataTableDto<TEntity>>(
        url,
        "POST",
        data,
      );
    },
    [buildUrl, apiRequest],
  );

  const create = useCallback(
    async <TEntity,>(
      controller: string,
      data: TEntity,
    ): Promise<TEntity[] | null> => {
      const url = buildUrl(controller);
      return apiRequest<TEntity[], TEntity[]>(url, "POST", [data]);
    },
    [buildUrl, apiRequest],
  );

  const post = useCallback(
    async <TEntity,>(
      controller: string,
      data: TEntity,
    ): Promise<TEntity[] | null> => {
      const url = buildUrl(controller);
      return apiRequest<TEntity[], TEntity[]>(url, "POST", [data]);
    },
    [buildUrl, apiRequest],
  );

  const createRange = useCallback(
    async <TEntity,>(
      controller: string,
      data: TEntity[],
    ): Promise<TEntity[] | null> => {
      const url = buildUrl(controller);
      return apiRequest<TEntity[], TEntity[]>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  const update = useCallback(
    async <TEntity,>(
      controller: string,
      data: TEntity,
      id: number | string,
    ): Promise<TEntity | null> => {
      const url = buildUrl(controller, "", id);
      return apiRequest<TEntity, TEntity>(url, "PUT", data);
    },
    [buildUrl, apiRequest],
  );

  const deleteMethod = useCallback(
    async <TEntity,>(
      controller: string,
      id: number | string,
    ): Promise<TEntity | null> => {
      const url = buildUrl(controller, "", id);
      return apiRequest<TEntity, TEntity>(url, "DELETE");
    },
    [buildUrl, apiRequest],
  );

  const deleteAllMail = useCallback(
    async <TEntity,>(controller: string): Promise<TEntity | null> => {
      const url = buildUrl(controller, "DeleteAll");
      return apiRequest<TEntity, TEntity>(url, "POST");
    },
    [buildUrl, apiRequest],
  );

  const timeslots = useCallback(
    async (
      endpoint: string,
      data: TimeSlotRequestDto,
    ): Promise<TimeSlotResponseDto[] | null> => {
      const url = buildUrl(endpoint);
      return apiRequest<TimeSlotRequestDto, TimeSlotResponseDto[]>(
        url,
        "POST",
        data,
      );
    },
    [buildUrl, apiRequest],
  );

  // Booking and unbooking are separate calls. Book returns the dates a recurring
  // booking could not have because they were full - saved as skipped dates.
  const bookTrainGroup = useCallback(
    async (data: TrainGroupParticipantBookDto): Promise<string[] | null> => {
      const url = buildUrl("TrainGroupParticipants", "Book");
      return apiRequest<TrainGroupParticipantBookDto, string[]>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  // Stops a recurring booking from a date on. Nothing is deleted.
  const endBooking = useCallback(
    async (id: number, data: TrainGroupParticipantRemoveDto): Promise<boolean | null> => {
      const url = buildUrl("TrainGroupParticipants", `${id}/End`);
      return apiRequest<TrainGroupParticipantRemoveDto, boolean>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  // Cancels a one-off. Nothing is deleted.
  const cancelBooking = useCallback(
    async (id: number, data: TrainGroupParticipantRemoveDto): Promise<boolean | null> => {
      const url = buildUrl("TrainGroupParticipants", `${id}/Cancel`);
      return apiRequest<TrainGroupParticipantRemoveDto, boolean>(url, "POST", data);
    },
    [buildUrl, apiRequest],
  );

  // Deactivate hides a plan from its member; only an admin can activate it again.
  const setWorkoutPlanActive = useCallback(
    async (id: number, isActive: boolean): Promise<boolean | null> => {
      const url = buildUrl("WorkoutPlans", `${id}/${isActive ? "Activate" : "Deactivate"}`);
      return apiRequest<undefined, boolean>(url, "POST");
    },
    [buildUrl, apiRequest],
  );

  // The health questionnaire. Each admin change returns the whole questionnaire as it
  // now stands, so the page can simply show what came back.
  const getQuestionnaire = useCallback(async (): Promise<QuestionnaireDto | null> => {
    const url = buildUrl("Questionnaires");
    return apiRequest<undefined, QuestionnaireDto>(url, "GET");
  }, [buildUrl, apiRequest]);

  const setQuestionnaireName = useCallback(
    async (name: string): Promise<QuestionnaireDto | null> => {
      const url = buildUrl("Questionnaires", "Name");
      return apiRequest<{ name: string }, QuestionnaireDto>(url, "PUT", { name });
    },
    [buildUrl, apiRequest],
  );

  const saveQuestionnaireQuestion = useCallback(
    async (question: QuestionnaireQuestionDto): Promise<QuestionnaireDto | null> => {
      const url =
        question.id > 0
          ? buildUrl("Questionnaires", `Questions/${question.id}`)
          : buildUrl("Questionnaires", "Questions");
      return apiRequest<QuestionnaireQuestionDto, QuestionnaireDto>(
        url,
        question.id > 0 ? "PUT" : "POST",
        question,
      );
    },
    [buildUrl, apiRequest],
  );

  const deleteQuestionnaireQuestion = useCallback(
    async (id: number): Promise<QuestionnaireDto | null> => {
      const url = buildUrl("Questionnaires", `Questions/${id}`);
      return apiRequest<undefined, QuestionnaireDto>(url, "DELETE");
    },
    [buildUrl, apiRequest],
  );

  const moveQuestionnaireQuestion = useCallback(
    async (id: number, direction: -1 | 1): Promise<QuestionnaireDto | null> => {
      const url = buildUrl("Questionnaires", `Questions/${id}/Move`);
      return apiRequest<{ direction: number }, QuestionnaireDto>(url, "POST", { direction });
    },
    [buildUrl, apiRequest],
  );

  // Without a userId these are the caller's own answers.
  const getQuestionnaireAnswers = useCallback(
    async (userId?: string): Promise<QuestionnaireAnswerDto[] | null> => {
      const url = buildUrl("Questionnaires", userId ? `Answers?userId=${userId}` : "Answers");
      return apiRequest<undefined, QuestionnaireAnswerDto[]>(url, "GET");
    },
    [buildUrl, apiRequest],
  );

  const saveQuestionnaireAnswers = useCallback(
    async (
      answers: QuestionnaireAnswerDto[],
      userId?: string,
    ): Promise<QuestionnaireAnswerDto[] | null> => {
      const url = buildUrl("Questionnaires", "Answers");
      return apiRequest<
        { userId?: string; answers: QuestionnaireAnswerDto[] },
        QuestionnaireAnswerDto[]
      >(url, "PUT", { userId, answers });
    },
    [buildUrl, apiRequest],
  );

  // Without a userId these are the caller's own. Staff may pass one.
  const getBookings = useCallback(
    async (userId?: string): Promise<TrainGroupParticipantBookingDto[] | null> => {
      const url = buildUrl("TrainGroupParticipants", "Bookings");
      return apiRequest<
        { userId?: string },
        TrainGroupParticipantBookingDto[]
      >(url, "POST", { userId });
    },
    [buildUrl, apiRequest],
  );

  const passwordForgot = useCallback(
    async (data: UserPasswordForgotDto): Promise<boolean> => {
      const url = buildUrl("Auth", "PasswordForgot");
      const result = await apiRequest<UserPasswordForgotDto, boolean>(
        url,
        "POST",
        data,
      );
      return result ?? false;
    },
    [buildUrl, apiRequest],
  );

  const passwordReset = useCallback(
    async (data: UserPasswordResetDto): Promise<boolean> => {
      const url = buildUrl("Auth", "PasswordReset");
      const result = await apiRequest<UserPasswordResetDto, boolean>(
        url,
        "POST",
        data,
      );
      return result ?? false;
    },
    [buildUrl, apiRequest],
  );

  const passwordChange = useCallback(
    async (data: UserPasswordChangeDto): Promise<boolean> => {
      const url = buildUrl("Auth", "PasswordChange");
      const result = await apiRequest<UserPasswordChangeDto, boolean>(
        url,
        "POST",
        data,
      );
      return result ?? false;
    },
    [buildUrl, apiRequest],
  );

  const login = useCallback(
    async (
      data: UserLoginRequestDto,
      authLogin: () => void,
    ): Promise<boolean> => {
      const url = buildUrl("Auth", "login");
      const result = await apiRequest<
        UserLoginRequestDto,
        UserLoginResponseDto
      >(url, "POST", data);
      if (!result) {
        showError(t("Login failed!"));
        return false;
      }

      const expireDate = new Date(Date.now() + TOKEN_EXPIRATION_MS);
      TokenService.setAccessToken(result.accessToken);
      TokenService.setRefreshToken(result.refreshToken);
      TokenService.setProfileImage(result.profileImage ?? "");
      TokenService.setFirstName(result.firstName ?? "");
      TokenService.setLastName(result.lastName ?? "");
      TokenService.setRefreshTokenExpireDate(expireDate.toISOString());
      console.debug(
        "Login successful, tokens set, expiration:",
        expireDate.toISOString(),
      );
      authLogin();
      showSuccess(t("Login successful!"));
      return true;
    },
    [buildUrl, apiRequest, showError, showSuccess],
  );

  const register = useCallback(
    async (data: UserRegisterDto, authLogin: () => void): Promise<boolean> => {
      const url = buildUrl("Auth", "register");
      const result = await apiRequest<UserRegisterDto, UserRegisterDto>(
        url,
        "POST",
        data,
      );
      if (!result) return false;

      const loginDto = new UserLoginRequestDto();
      loginDto.userNameOrEmail = data.email;
      loginDto.password = data.password;
      showSuccess(t("Registration successful!"));
      return login(loginDto, authLogin);
    },
    [buildUrl, apiRequest, showSuccess, login],
  );

  const logout = useCallback(
    async (authLogout: () => void): Promise<void> => {
      const url = buildUrl("Auth", "logout");
      const result = await apiRequest<
        ApiResponseDto<boolean>,
        ApiResponseDto<boolean>
      >(url, "POST");
      if (result?.isSucceed) {
        showSuccess(t("Logout successful!"));
      }
      TokenService.logout();
      authLogout();
    },
    [buildUrl, apiRequest, showSuccess],
  );

  const emailSend = useCallback(
    async (data: MailSendDto): Promise<boolean> => {
      const url = buildUrl("mails", "Send");
      const result = await apiRequest<MailSendDto, boolean>(url, "POST", data);
      return result ?? false;
    },
    [buildUrl, apiRequest],
  );

  const getChartData = useCallback(async (): Promise<ChartData | null> => {
    const url = buildUrl("charts");
    return apiRequest<null, ChartData>(url, "GET");
  }, [buildUrl, apiRequest]);

  const getGoogle = useCallback(
    async <TEntity,>(controller: string): Promise<TEntity | null> => {
      const url = buildUrl(controller, "");
      return apiRequest<TEntity, TEntity>(url, "GET");
    },
    [buildUrl, apiRequest],
  );

  return {
    get,
    getGoogle,
    getDataLookup,
    addSubscription,
    requestSubscription,
    decideSubscription,
    removeSubscription,
    getSubscriptionBalance,
    seedInitialSubscriptionBalances,
    getWorkoutPlanStartContext,
    startWorkoutPlanRecording,
    stopWorkoutPlanRecording,
    saveWorkoutPlanFeedback,
    getDataAutoComplete,
    getDataGrid,
    post,
    create,
    createRange,
    update,
    delete: deleteMethod,
    deleteAllMail,
    timeslots,
    bookTrainGroup,
    endBooking,
    cancelBooking,
    getBookings,
    setWorkoutPlanActive,
    getQuestionnaire,
    setQuestionnaireName,
    saveQuestionnaireQuestion,
    deleteQuestionnaireQuestion,
    moveQuestionnaireQuestion,
    getQuestionnaireAnswers,
    saveQuestionnaireAnswers,
    passwordForgot,
    passwordReset,
    passwordChange,
    login,
    register,
    logout,
    emailSend,
    getChartData,
  };
};
