using System.Net;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.Tests;

public sealed class TcmbCurrencyServiceTests
{
    [Fact]
    public void GetLastBusinessDayOfMonth_StepsBackFromWeekend()
    {
        var reportingMonth = new ReportingMonth(2026, 5);

        var date = TcmbCurrencyService.GetLastBusinessDayOfMonth(reportingMonth);

        Assert.Equal(new DateOnly(2026, 5, 29), date);
    }

    [Fact]
    public void BuildDailyRateUrl_UsesTcmbArchivePattern()
    {
        var url = TcmbCurrencyService.BuildDailyRateUrl(new DateOnly(2024, 5, 31));

        Assert.Equal("https://www.tcmb.gov.tr/kurlar/202405/31052024.xml", url);
    }

    [Fact]
    public void ParseEurTryForexSellingRate_ReadsEurForexSellingFromTcmbXml()
    {
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <Tarih_Date Tarih="31.05.2024">
                <Currency Kod="USD" CurrencyCode="USD">
                    <ForexSelling>32.1918</ForexSelling>
                </Currency>
                <Currency Kod="EUR" CurrencyCode="EUR">
                    <ForexSelling>34.8910</ForexSelling>
                </Currency>
            </Tarih_Date>
            """;

        var rate = TcmbCurrencyService.ParseEurTryForexSellingRate(xml, new DateOnly(2024, 5, 31));

        Assert.Equal("EUR", rate.CurrencyCode);
        Assert.Equal(34.8910m, rate.ForexSellingRate);
        Assert.Equal(new DateOnly(2024, 5, 31), rate.RateDate);
        Assert.Equal("TCMB", rate.Source);
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_FallsBackToPreviousBusinessDayWhenXmlIsMissing()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            var url = request.RequestUri!.ToString();
            if (url.Contains("28062024", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (url.Contains("27062024", StringComparison.Ordinal))
            {
                return XmlResponse("""
                    <Tarih_Date>
                        <Currency CurrencyCode="EUR">
                            <ForexSelling>35.1234</ForexSelling>
                        </Currency>
                    </Tarih_Date>
                    """);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new TcmbCurrencyService(new HttpClient(handler));

        var rate = await service.GetEurTryForexSellingRateAsync(new ReportingMonth(2024, 6), CancellationToken.None);

        Assert.Equal(new DateOnly(2024, 6, 27), rate.RateDate);
        Assert.Equal(35.1234m, rate.ForexSellingRate);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_CachesRateByReportingMonth()
    {
        var handler = new FakeHttpMessageHandler(_ => XmlResponse("""
            <Tarih_Date>
                <Currency CurrencyCode="EUR">
                    <ForexSelling>34.8910</ForexSelling>
                </Currency>
            </Tarih_Date>
            """));
        var service = new TcmbCurrencyService(new HttpClient(handler));

        var first = await service.GetEurTryForexSellingRateAsync(new ReportingMonth(2024, 5), CancellationToken.None);
        var second = await service.GetEurTryForexSellingRateAsync(new ReportingMonth(2024, 5), CancellationToken.None);

        Assert.Same(first, second);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_ThrowsLookupExceptionWhenNoRateCanBeFetched()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var service = new TcmbCurrencyService(new HttpClient(handler));

        var ex = await Assert.ThrowsAsync<TcmbCurrencyLookupException>(() =>
            service.GetEurTryForexSellingRateAsync(new ReportingMonth(2024, 5), CancellationToken.None));

        Assert.Contains(ex.Messages, message => message.Code == "TcmbLookupFailed");
        Assert.Contains(ex.Messages, message => message.Code == "TcmbRateNotFound");
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_TreatsRequestTimeoutAsWarningAndFallsBack()
    {
        // May 2026: last business day is Fri 29; previous business day is Thu 28.
        var handler = new FakeHttpMessageHandler(request =>
        {
            var url = request.RequestUri!.ToString();
            if (url.Contains("29052026", StringComparison.Ordinal))
            {
                // HttpClient surfaces a request timeout as TaskCanceledException.
                throw new TaskCanceledException("The request timed out.");
            }

            if (url.Contains("28052026", StringComparison.Ordinal))
            {
                return XmlResponse("""
                    <Tarih_Date>
                        <Currency CurrencyCode="EUR">
                            <ForexSelling>36.5000</ForexSelling>
                        </Currency>
                    </Tarih_Date>
                    """);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new TcmbCurrencyService(new HttpClient(handler));

        var rate = await service.GetEurTryForexSellingRateAsync(new ReportingMonth(2026, 5), CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 5, 28), rate.RateDate);
        Assert.Equal(36.5000m, rate.ForexSellingRate);
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_PropagatesCallerCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var handler = new FakeHttpMessageHandler(_ => throw new TaskCanceledException("cancelled"));
        var service = new TcmbCurrencyService(new HttpClient(handler));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetEurTryForexSellingRateAsync(new ReportingMonth(2026, 5), cts.Token));
    }

    [Fact]
    public async Task GetEurTryForexSellingRateAsync_FutureReportingMonth_FailsFastWithoutRequests()
    {
        // A month far in the future: its last business day cannot have a published rate.
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var service = new TcmbCurrencyService(new HttpClient(handler));

        var ex = await Assert.ThrowsAsync<TcmbCurrencyLookupException>(() =>
            service.GetEurTryForexSellingRateAsync(new ReportingMonth(2099, 12), CancellationToken.None));

        Assert.Contains(ex.Messages, m => m.Code == "TcmbFutureMonth");
        Assert.Equal(0, handler.RequestCount); // no pointless HTTP calls for a future month
    }

    [Fact]
    public void CreateManualEurTryRate_ReturnsManualCurrencyRate()
    {
        var rate = TcmbCurrencyService.CreateManualEurTryRate(42.50m, new DateOnly(2026, 5, 29));

        Assert.Equal("EUR", rate.CurrencyCode);
        Assert.Equal(42.50m, rate.ForexSellingRate);
        Assert.Equal("Manual", rate.Source);
    }

    [Fact]
    public void CreateManualEurTryRate_RejectsZeroOrNegativeRate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TcmbCurrencyService.CreateManualEurTryRate(0, new DateOnly(2026, 5, 29)));
    }

    private static HttpResponseMessage XmlResponse(string xml)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(xml)
        };
    }

    private sealed class FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(handler(request));
        }
    }
}
