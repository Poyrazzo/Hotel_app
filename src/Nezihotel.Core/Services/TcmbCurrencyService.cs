using System.Globalization;
using System.Net;
using System.Xml.Linq;
using Nezihotel.Core.Models;

namespace Nezihotel.Core.Services;

public sealed class TcmbCurrencyService : ITcmbCurrencyService
{
    private const int MaxBusinessDayLookback = 10;
    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);
    private readonly HttpClient _httpClient;
    private readonly Dictionary<ReportingMonth, CurrencyRate> _cache = [];

    public TcmbCurrencyService()
        : this(CreateDefaultHttpClient())
    {
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        var client = new HttpClient { Timeout = DefaultRequestTimeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NezihotelTgaReporter/1.0");
        return client;
    }

    public TcmbCurrencyService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<CurrencyRate> GetEurTryForexSellingRateAsync(
        ReportingMonth reportingMonth,
        CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(reportingMonth, out var cachedRate))
        {
            return cachedRate;
        }

        var messages = new List<ValidationMessage>();
        var targetDate = GetLastBusinessDayOfMonth(reportingMonth);

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (targetDate > today)
        {
            throw new TcmbCurrencyLookupException(
                "Reporting month has not ended yet.",
                [
                    Warning(
                        "TcmbFutureMonth",
                        $"The reporting month's last business day ({targetDate:yyyy-MM-dd}) has not arrived yet, so TCMB has not published the month-end rate."),
                    Error(
                        "TcmbLookupFailed",
                        "The selected reporting month is not finished. Enter the rate manually, or fetch again after the month ends.")
                ]);
        }

        for (var date = targetDate; date.Month == reportingMonth.Month && messages.Count < MaxBusinessDayLookback; date = PreviousBusinessDay(date))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var url = BuildDailyRateUrl(date);
            try
            {
                using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    messages.Add(Warning("TcmbRateNotFound", $"TCMB rate XML was not available for {date:yyyy-MM-dd}."));
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    messages.Add(Warning("TcmbHttpError", $"TCMB returned {(int)response.StatusCode} for {date:yyyy-MM-dd}."));
                    continue;
                }

                var xml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                var rate = ParseEurTryForexSellingRate(xml, date);
                _cache[reportingMonth] = rate;
                return rate;
            }
            catch (HttpRequestException ex)
            {
                messages.Add(Warning("TcmbNetworkError", $"TCMB request failed for {date:yyyy-MM-dd}. {ex.Message}"));
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                messages.Add(Warning("TcmbTimeout", $"TCMB request timed out for {date:yyyy-MM-dd}."));
            }
            catch (FormatException ex)
            {
                messages.Add(Warning("TcmbXmlParseError", $"TCMB XML could not be parsed for {date:yyyy-MM-dd}. {ex.Message}"));
            }
        }

        messages.Add(Error("TcmbLookupFailed", "Could not fetch EUR/TRY Forex Selling rate from TCMB. Enter the rate manually."));
        throw new TcmbCurrencyLookupException("TCMB EUR/TRY lookup failed.", messages);
    }

    public static CurrencyRate CreateManualEurTryRate(decimal forexSellingRate, DateOnly rateDate)
    {
        if (forexSellingRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(forexSellingRate), "Manual EUR/TRY rate must be greater than zero.");
        }

        return new CurrencyRate("EUR", forexSellingRate, rateDate, "Manual");
    }

    public static DateOnly GetLastBusinessDayOfMonth(ReportingMonth reportingMonth)
    {
        var date = reportingMonth.EndDateExclusive.AddDays(-1);
        while (IsWeekend(date))
        {
            date = date.AddDays(-1);
        }

        return date;
    }

    public static string BuildDailyRateUrl(DateOnly date)
    {
        return FormattableString.Invariant($"https://www.tcmb.gov.tr/kurlar/{date:yyyyMM}/{date:ddMMyyyy}.xml");
    }

    public static CurrencyRate ParseEurTryForexSellingRate(string xml, DateOnly rateDate)
    {
        var document = XDocument.Parse(xml);
        var eurCurrency = document
            .Descendants("Currency")
            .FirstOrDefault(element =>
                string.Equals((string?)element.Attribute("CurrencyCode"), "EUR", StringComparison.OrdinalIgnoreCase) ||
                string.Equals((string?)element.Attribute("Kod"), "EUR", StringComparison.OrdinalIgnoreCase));

        if (eurCurrency is null)
        {
            throw new FormatException("EUR currency element was not found.");
        }

        var forexSellingText = eurCurrency.Element("ForexSelling")?.Value;
        if (string.IsNullOrWhiteSpace(forexSellingText))
        {
            throw new FormatException("EUR ForexSelling value was empty.");
        }

        if (!decimal.TryParse(forexSellingText, NumberStyles.Number, CultureInfo.InvariantCulture, out var forexSellingRate))
        {
            throw new FormatException($"EUR ForexSelling value '{forexSellingText}' was not a valid decimal number.");
        }

        return new CurrencyRate("EUR", forexSellingRate, rateDate, "TCMB");
    }

    private static DateOnly PreviousBusinessDay(DateOnly date)
    {
        do
        {
            date = date.AddDays(-1);
        }
        while (IsWeekend(date));

        return date;
    }

    private static bool IsWeekend(DateOnly date)
    {
        return date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
    }

    private static ValidationMessage Warning(string code, string message)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Warning);
    }

    private static ValidationMessage Error(string code, string message)
    {
        return new ValidationMessage(code, message, ValidationSeverity.Error);
    }
}
