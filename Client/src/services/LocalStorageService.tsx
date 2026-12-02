// A workout's 1-hour alert on this device. Its message stays, reloads included, until
// it is closed; the sound plays only when the alert is first given.
export interface HourAlert {
  recordingId: number;
  isClosed: boolean;
}

export class LocalStorageService {
  //
  //    Retrive data.
  //
  public static getThemeScale = (): number | undefined =>
    this.returnNumber("themeScale");

  public static getThemeName = (): string | undefined =>
    this.returnString("themeName");

  public static getLanguage = (): string | undefined =>
    this.returnString("language");

  public static getAccessToken = (): string | undefined =>
    this.returnString("accessToken");

  public static getRefreshToken = (): string | undefined =>
    this.returnString("refreshToken");

  public static getRefreshTokenExpireDate = (): string | undefined =>
    this.returnString("refreshTokenExpireDate");

  public static getProfileImage = (): string | undefined =>
    this.returnString("profileImage");

  public static getFirstName = (): string | undefined =>
    this.returnString("firstName");

  public static getLastName = (): string | undefined =>
    this.returnString("lastName");

  // Off until the member turns it on on this device.
  public static getKeepScreenOn = (): boolean =>
    localStorage.getItem("keepScreenOn") === "true";

  // The workouts this device has already given the 1-hour alert for.
  public static getHourAlerts = (): HourAlert[] => {
    try {
      const value: unknown = JSON.parse(
        localStorage.getItem("hourAlerts") ?? "[]",
      );
      return Array.isArray(value)
        ? value.filter(
            (x): x is HourAlert =>
              typeof x === "object" &&
              x !== null &&
              typeof (x as HourAlert).recordingId === "number",
          )
        : [];
    } catch {
      return [];
    }
  };

  //
  //    Set data.
  //
  public static setThemeScale = (value: number) =>
    localStorage.setItem("themeScale", value.toString());

  public static setThemeName = (value: string = "") =>
    localStorage.setItem("themeName", value);

  public static setLanguage = (value: string = "") =>
    localStorage.setItem("language", value);

  public static setAccessToken = (value: string = "") =>
    localStorage.setItem("accessToken", value);

  public static setRefreshToken = (value: string = "") =>
    localStorage.setItem("refreshToken", value);

  public static setRefreshTokenExpireDate = (value: string = "") =>
    localStorage.setItem("refreshTokenExpireDate", value);

  public static setProfileImage = (value: string = "") =>
    localStorage.setItem("profileImage", value);

  public static setFirstName = (value: string = "") =>
    localStorage.setItem("firstName", value);

  public static setLastName = (value: string = "") =>
    localStorage.setItem("lastName", value);

  public static setKeepScreenOn = (value: boolean) =>
    localStorage.setItem("keepScreenOn", value ? "true" : "false");

  public static setHourAlerts = (value: HourAlert[]) =>
    localStorage.setItem("hourAlerts", JSON.stringify(value));

  //
  //  Retrieve data logic.
  //
  private static returnString = (fieldName: string): string | undefined => {
    const value = localStorage.getItem(fieldName);
    if (!value || value.length === 0) {
      return undefined;
    }

    return value.length > 0 ? value : undefined;
  };

  private static returnNumber = (fieldName: string): number | undefined => {
    const value = localStorage.getItem(fieldName);
    if (!value || value.length === 0) {
      return undefined;
    }

    return +value;
  };
}
