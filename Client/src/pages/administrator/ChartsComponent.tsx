import { useEffect, useState } from "react";
import { Card } from "primereact/card";
import { Tag } from "primereact/tag";
import { SelectButton } from "primereact/selectbutton";
import { ChartData } from "../../model/core/chart/ChartData";
import { Chart } from "primereact/chart";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";
import { LocalStorageService } from "../../services/LocalStorageService";
import { SubscriptionBucketDto } from "../../model/entities/subscription/SubscriptionChartsDto";
import SubscriptionBalanceTag from "../subscription/SubscriptionBalanceTag";
import AttendanceChartsComponent from "./AttendanceChartsComponent";

type SubscriptionPeriod = "WEEK" | "MONTH" | "YEAR";

// A floor, not a fixed height. The chart is a flex child that takes whatever the card
// has spare, so a row of cards lines up and no panel is left half empty; this only
// stops it collapsing when the card is short.
const MIN_CHART_HEIGHT = "16rem";

// PrimeReact renders the chart inside a div of its own that has no height, so chart.js
// measures that rather than the box we put it in and falls back to its default canvas
// height. Filling the wrapper is what lets the card's height reach the canvas.
const cardPassThrough = {
  body: { className: "h-full flex flex-column" },
  content: { className: "flex-1 flex flex-column" },
};

// A single accent carries the neutral charts; red through green is kept for the one
// chart where the colour means something - how close a member is to running out.
const ACCENT = "#60A5FA";
const ACCENT_SOFT = "rgba(96, 165, 250, 0.25)";
const GOOD = "#34D399";
const WARN = "#FBBF24";
const BAD = "#F87171";

export default function ChartsComponent() {
  const [chartData, setChartData] = useState<ChartData | null>(null);
  // The subscriptions chart opens on months, as it always has.
  const [subscriptionPeriod, setSubscriptionPeriod] =
    useState<SubscriptionPeriod>("MONTH");
  const apiService = useApiService();
  const { t } = useTranslator();

  useEffect(() => {
    apiService.getChartData().then((data) => {
      if (data) {
        setChartData(data);
      }
    });
  }, []);

  if (!chartData) {
    return <div>{t("Loading charts")}...</div>;
  }

  // Chart.js paints its own text and grid lines and knows nothing about the theme, so
  // the colours are read off the stylesheet. An unknown variable comes back empty and
  // chart.js falls back to its default, which is the behaviour we had before.
  const style = getComputedStyle(document.documentElement);
  const textColor = style.getPropertyValue("--text-color");
  const mutedColor = style.getPropertyValue("--text-color-secondary");
  const gridColor = style.getPropertyValue("--surface-border");

  // maintainAspectRatio is the whole point of this object. Left on, chart.js sizes the
  // canvas from its own ratio and parks it against the left edge of the card; off, the
  // canvas fills the box it is given, which is what centres everything.
  const axisOptions = {
    responsive: true,
    maintainAspectRatio: false,
    plugins: {
      legend: { display: false },
      tooltip: { displayColors: false },
    },
    scales: {
      x: {
        ticks: { color: mutedColor },
        grid: { display: false },
        border: { color: gridColor },
      },
      y: {
        beginAtZero: true,
        ticks: { color: mutedColor, precision: 0 },
        grid: { color: gridColor, drawBorder: false },
        border: { display: false },
      },
    },
  };

  const doughnutOptions = {
    responsive: true,
    maintainAspectRatio: false,
    cutout: "68%",
    plugins: {
      legend: { position: "bottom" as const, labels: { color: textColor } },
    },
  };

  const bar = (label: string, values: number[], colour: string | string[]) => ({
    label,
    data: values,
    backgroundColor: colour,
    borderRadius: 6,
    // Four buckets across a wide card would otherwise each be a slab.
    maxBarThickness: 56,
  });

  const dailyEmailChartData = {
    labels: chartData.dailyEmails.map((d) => new Date(d.date).toLocaleDateString()),
    datasets: [bar(t("Emails Sent"), chartData.dailyEmails.map((d) => d.count), ACCENT)],
  };

  const availableEmailsData = {
    labels: [t("Used"), t("Available")],
    datasets: [
      {
        data: [500 - chartData.availableEmails, chartData.availableEmails],
        backgroundColor: [WARN, ACCENT],
        hoverBackgroundColor: [WARN, ACCENT],
        borderWidth: 0,
      },
    ],
  };

  const userGrowthChartData = {
    labels: chartData.userGrowth.map((d) => new Date(d.date).toLocaleDateString()),
    datasets: [
      {
        label: t("Cumulative Users"),
        data: chartData.userGrowth.map((d) => d.cumulative),
        fill: true,
        backgroundColor: ACCENT_SOFT,
        borderColor: ACCENT,
        pointBackgroundColor: ACCENT,
        pointRadius: 2,
        tension: 0.35,
      },
    ],
  };

  const subscriptions = chartData.subscriptions;

  // Dates in the app's language rather than the browser's, as the booking page has them.
  const language = LocalStorageService.getLanguage() ?? "el";

  // Short month and a two digit year: twelve of them have to sit side by side.
  const monthLabel = (year: number, month: number): string =>
    new Date(year, month - 1, 1).toLocaleDateString(language, {
      month: "short",
      year: "2-digit",
    });

  const dayAndMonth = (date: Date): string =>
    date.toLocaleDateString(language, { day: "numeric", month: "numeric" });

  // The bars of the chosen period, and the fuller name each gets in its tooltip: a week
  // is labelled by its Monday and spelled out to its Sunday on hover.
  const subscriptionSeries = ((): {
    labels: string[];
    titles: string[];
    amounts: number[];
  } => {
    if (!subscriptions) return { labels: [], titles: [], amounts: [] };

    if (subscriptionPeriod === "WEEK") {
      const mondays = subscriptions.weeklyApproved.map(
        (x) => new Date(x.year, x.month - 1, x.day)
      );
      return {
        labels: mondays.map(dayAndMonth),
        titles: mondays.map(
          (x) =>
            `${dayAndMonth(x)} – ${dayAndMonth(new Date(x.getFullYear(), x.getMonth(), x.getDate() + 6))}`
        ),
        amounts: subscriptions.weeklyApproved.map((x) => x.amount),
      };
    }

    if (subscriptionPeriod === "YEAR") {
      const years = subscriptions.yearlyApproved.map((x) => x.year.toString());
      return {
        labels: years,
        titles: years,
        amounts: subscriptions.yearlyApproved.map((x) => x.amount),
      };
    }

    return {
      labels: subscriptions.monthlyApproved.map((x) => monthLabel(x.year, x.month)),
      titles: subscriptions.monthlyApproved.map((x) =>
        new Date(x.year, x.month - 1, 1).toLocaleDateString(language, {
          month: "long",
          year: "numeric",
        })
      ),
      amounts: subscriptions.monthlyApproved.map((x) => x.amount),
    };
  })();

  const subscriptionTitles: Record<SubscriptionPeriod, string> = {
    WEEK: t("Subscriptions added per week"),
    MONTH: t("Subscriptions added per month"),
    YEAR: t("Subscriptions added per year"),
  };

  const subscriptionOptions = {
    ...axisOptions,
    plugins: {
      ...axisOptions.plugins,
      tooltip: {
        ...axisOptions.plugins.tooltip,
        callbacks: {
          title: (items: { dataIndex: number }[]) =>
            items.length > 0 ? subscriptionSeries.titles[items[0].dataIndex] : "",
        },
      },
    },
  };

  const bucketLabel = (bucket: SubscriptionBucketDto): string => {
    switch (bucket.key) {
      case "ONE_OR_LESS":
        return `1 ${t("or fewer")}`;
      case "TWO_TO_FIVE":
        return "2 - 5";
      case "SIX_TO_TEN":
        return "6 - 10";
      default:
        return `11+`;
    }
  };

  const subscriptionsData = {
    labels: subscriptionSeries.labels,
    datasets: [bar(t("Subscriptions"), subscriptionSeries.amounts, ACCENT)],
  };

  const bucketsData = {
    labels: subscriptions?.buckets.map(bucketLabel) ?? [],
    datasets: [
      // Running out on the left, comfortable on the right.
      bar(t("Members"), subscriptions?.buckets.map((x) => x.count) ?? [], [
        BAD,
        WARN,
        ACCENT,
        GOOD,
      ]),
    ],
  };

  return (
    <div className="grid">
      <div className="col-12 md:col-4">
        <Card
          className="h-full"
          pt={cardPassThrough}
          title={t("Daily Emails Sent (Last 7 Days)")}
        >
          <div
            className="flex-1"
            style={{ minHeight: MIN_CHART_HEIGHT }}
          >
            <Chart
              type="bar"
              data={dailyEmailChartData}
              options={axisOptions}
              style={{ height: "100%" }}
            />
          </div>
        </Card>
      </div>

      <div className="col-12 md:col-4">
        <Card
          className="h-full"
          pt={cardPassThrough}
          title={t("Available Emails (Out of 500)")}
        >
          <div
            className="flex-1"
            style={{ minHeight: MIN_CHART_HEIGHT }}
          >
            <Chart
              type="doughnut"
              data={availableEmailsData}
              options={doughnutOptions}
              style={{ height: "100%" }}
            />
          </div>
        </Card>
      </div>

      <div className="col-12 md:col-4">
        <Card
          className="h-full"
          pt={cardPassThrough}
          title={t("User Growth")}
        >
          <div
            className="flex-1"
            style={{ minHeight: MIN_CHART_HEIGHT }}
          >
            <Chart
              type="line"
              data={userGrowthChartData}
              options={axisOptions}
              style={{ height: "100%" }}
            />
          </div>
        </Card>
      </div>

      {subscriptions && (
        <>
          <div className="col-12 md:col-6">
            <Card
              className="h-full"
              pt={cardPassThrough}
              title={
                <div className="flex flex-wrap align-items-center justify-content-between gap-2">
                  <span>{subscriptionTitles[subscriptionPeriod]}</span>
                  <SelectButton
                    value={subscriptionPeriod}
                    onChange={(e) => e.value && setSubscriptionPeriod(e.value)}
                    options={[
                      { label: t("Week"), value: "WEEK" },
                      { label: t("Month"), value: "MONTH" },
                      { label: t("Year"), value: "YEAR" },
                    ]}
                  />
                </div>
              }
            >
              <div
                className="flex-1"
                style={{ minHeight: MIN_CHART_HEIGHT }}
              >
                <Chart
                  type="bar"
                  data={subscriptionsData}
                  options={subscriptionOptions}
                  style={{ height: "100%" }}
                />
              </div>

              {/* The queue behind the chart: what has been asked for and not yet
                  answered, longest wait first. Stays its natural size - only the
                  chart above it stretches. */}
              <div className="flex-none mt-4 pt-3 border-top-1 surface-border">
                <h4 className="mt-0 mb-2">{t("Waiting for approval")}</h4>

                {subscriptions.oldestPendingRequests.length === 0 ? (
                  <p className="m-0 text-color-secondary">
                    {t("No requests are waiting")}.
                  </p>
                ) : (
                  <ul className="list-none p-0 m-0">
                    {subscriptions.oldestPendingRequests.map((request) => (
                      <li
                        key={request.id}
                        className="flex align-items-center justify-content-between gap-3 py-2 border-bottom-1 surface-border"
                      >
                        <span className="white-space-nowrap overflow-hidden text-overflow-ellipsis">
                          {request.fullName}
                        </span>

                        <div className="flex align-items-center gap-2 flex-none">
                          {/* The number sits inside the sentence rather than in front
                              of it: greek puts the "ago" first, so appending a word
                              would read backwards there. */}
                          <span className="text-color-secondary text-sm white-space-nowrap">
                            {t("_0_days_ago").replace(
                              "{0}",
                              request.waitingDays.toString()
                            )}
                          </span>
                          <Tag
                            severity="warning"
                            value={request.requestedAmount.toString()}
                          />
                        </div>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </Card>
          </div>

          <div className="col-12 md:col-6">
            <Card
              className="h-full"
              pt={cardPassThrough}
              title={t("Members by remaining subscriptions")}
            >
              <div
                className="flex-1"
                style={{ minHeight: MIN_CHART_HEIGHT }}
              >
                <Chart
                  type="bar"
                  data={bucketsData}
                  options={axisOptions}
                  style={{ height: "100%" }}
                />
              </div>

              {/* Stays its natural size - only the chart above it stretches. */}
              <div className="flex-none mt-4 pt-3 border-top-1 surface-border">
                <h4 className="mt-0 mb-2">{t("Furthest behind")}</h4>

                {subscriptions.topDebtors.length === 0 ? (
                  <p className="m-0 text-color-secondary">
                    {t("Nobody is in the negative")}.
                  </p>
                ) : (
                  <ul className="list-none p-0 m-0">
                    {subscriptions.topDebtors.map((debtor) => (
                      <li
                        key={debtor.userId}
                        className="flex align-items-center justify-content-between gap-3 py-2 border-bottom-1 surface-border"
                      >
                        <span className="white-space-nowrap overflow-hidden text-overflow-ellipsis">
                          {debtor.fullName}
                        </span>
                        <SubscriptionBalanceTag balance={debtor.balance} />
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </Card>
          </div>
        </>
      )}

      {chartData.attendances && (
        <div className="col-12">
          <AttendanceChartsComponent attendances={chartData.attendances} />
        </div>
      )}
    </div>
  );
}
