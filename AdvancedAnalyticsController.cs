
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using InsightX.API.Data;
using InsightX.API.Models;
using System.Globalization;
using System.Security.Claims;

namespace InsightX.API.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/datasets")]
    public class AdvancedAnalyticsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public AdvancedAnalyticsController(
            AppDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        // Check dataset ownership
        private async Task<Dataset?> FindOwnedDatasetAsync(int id)
        {
            var userId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return null;

            return await _context.Datasets
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    d => d.Id == id && d.OwnerId == userId);
        }

        private string GetFilePath(Dataset dataset)
        {
            return Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                Path.GetFileName(dataset.StoredFileName)
            );
        }

        private static decimal Median(IEnumerable<decimal> values)
        {
            var sorted = values.OrderBy(x => x).ToList();

            int middle = sorted.Count / 2;

            if (sorted.Count % 2 == 1)
                return sorted[middle];

            return (sorted[middle - 1] + sorted[middle]) / 2m;
        }

        // GET: api/datasets/2/customer-segments
        [HttpGet("{id:int}/customer-segments")]
        public async Task<IActionResult> GetCustomerSegments(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = GetFilePath(dataset);

            if (!System.IO.File.Exists(filePath))
                return NotFound("Dataset file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int customerIndex = Array.FindIndex(
                headers,
                h =>
                {
                    var name = h.Trim()
                        .Replace("_", "")
                        .Replace(" ", "")
                        .ToLowerInvariant();

                    return name == "customerid"
                        || name == "customer"
                        || name == "customername";
                });

            int salesIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals(
                    "Sales",
                    StringComparison.OrdinalIgnoreCase));

            if (customerIndex == -1)
            {
                return BadRequest(
                    "Customer segmentation requires a CustomerId, Customer or CustomerName column.");
            }

            if (salesIndex == -1)
                return BadRequest("CSV must contain a Sales column.");

            var records = new List<(string Customer, decimal Sales)>();

            int skippedRows = 0;

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                int requiredIndex = Math.Max(
                    customerIndex,
                    salesIndex
                );

                if (values.Length <= requiredIndex)
                {
                    skippedRows++;
                    continue;
                }

                string customer = values[customerIndex].Trim();

                if (string.IsNullOrWhiteSpace(customer) ||
                    !decimal.TryParse(
                        values[salesIndex].Trim(),
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out decimal sales))
                {
                    skippedRows++;
                    continue;
                }

                records.Add((customer, sales));
            }

            if (records.Count == 0)
                return BadRequest("No valid customer sales records found.");

            var customers = records
                .GroupBy(
                    r => r.Customer,
                    StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    CustomerId = g.Key,
                    TotalSpend = g.Sum(r => r.Sales),
                    PurchaseCount = g.Count(),
                    AverageOrderValue = g.Average(r => r.Sales)
                })
                .ToList();

            if (customers.Count < 2)
            {
                return BadRequest(
                    "At least two different customers are required.");
            }

            decimal medianSpend = Median(
                customers.Select(c => c.TotalSpend));

            decimal medianPurchases = Median(
                customers.Select(c => (decimal)c.PurchaseCount));

            var segmentedCustomers = customers
                .Select(customer =>
                {
                    bool highSpend =
                        customer.TotalSpend >= medianSpend;

                    bool highFrequency =
                        customer.PurchaseCount >= medianPurchases;

                    string segment;

                    if (highSpend && highFrequency)
                        segment = "High Value";

                    else if (highSpend)
                        segment = "Big Spenders";

                    else if (highFrequency)
                        segment = "Frequent Buyers";

                    else
                        segment = "Low Engagement";

                    return new
                    {
                        customer.CustomerId,
                        customer.TotalSpend,
                        customer.PurchaseCount,
                        AverageOrderValue =
                            Math.Round(customer.AverageOrderValue, 2),
                        Segment = segment
                    };
                })
                .OrderByDescending(c => c.TotalSpend)
                .ToList();

            var summary = segmentedCustomers
                .GroupBy(c => c.Segment)
                .Select(g => new
                {
                    Segment = g.Key,
                    CustomerCount = g.Count()
                })
                .ToList();

            return Ok(new
            {
                DatasetId = id,
                TotalCustomers = segmentedCustomers.Count,
                ValidRecords = records.Count,
                SkippedRows = skippedRows,
                MedianSpend = medianSpend,
                MedianPurchases = medianPurchases,
                Method = "Median-based customer segmentation",
                SegmentSummary = summary,
                Customers = segmentedCustomers
            });
        }

        // GET: api/datasets/2/forecast?periods=7
        [HttpGet("{id:int}/forecast")]
        public async Task<IActionResult> GetSalesForecast(
            int id,
            [FromQuery] int periods = 7)
        {
            if (periods < 1 || periods > 30)
            {
                return BadRequest(
                    "Forecast periods must be between 1 and 30.");
            }

            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = GetFilePath(dataset);

            if (!System.IO.File.Exists(filePath))
                return NotFound("Dataset file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int dateIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals(
                    "Date",
                    StringComparison.OrdinalIgnoreCase));

            int salesIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals(
                    "Sales",
                    StringComparison.OrdinalIgnoreCase));

            if (dateIndex == -1 || salesIndex == -1)
            {
                return BadRequest(
                    "CSV must contain Date and Sales columns.");
            }

            var records = new List<(DateTime Date, decimal Sales)>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                if (values.Length <= Math.Max(dateIndex, salesIndex))
                    continue;

                if (!DateTime.TryParse(
                    values[dateIndex].Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime date))
                {
                    continue;
                }

                if (!decimal.TryParse(
                    values[salesIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal sales))
                {
                    continue;
                }

                records.Add((date.Date, sales));
            }

            if (records.Count == 0)
                return BadRequest("No valid dated sales records found.");

            var historicalSales = records
                .GroupBy(r => r.Date)
                .Select(g => new
                {
                    Date = g.Key,
                    TotalSales = g.Sum(r => r.Sales)
                })
                .OrderBy(x => x.Date)
                .ToList();

            if (historicalSales.Count < 3)
            {
                return BadRequest(
                    "At least three different dates are required for forecasting.");
            }

            var firstDate = historicalSales.First().Date;
            var lastDate = historicalSales.Last().Date;

            var xValues = historicalSales
                .Select(p => (decimal)(p.Date - firstDate).TotalDays)
                .ToList();

            decimal meanX = xValues.Average();

            decimal meanY = historicalSales
                .Average(p => p.TotalSales);

            decimal denominator = xValues.Sum(
                x => (x - meanX) * (x - meanX));

            if (denominator == 0)
                return BadRequest("Insufficient date variation.");

            decimal numerator = 0;

            for (int i = 0; i < historicalSales.Count; i++)
            {
                numerator +=
                    (xValues[i] - meanX) *
                    (historicalSales[i].TotalSales - meanY);
            }

            // Linear regression
            decimal slope = numerator / denominator;

            decimal intercept = meanY - (slope * meanX);

            string trendDirection =
                slope > 0.01m ? "Increasing" :
                slope < -0.01m ? "Decreasing" :
                "Stable";

            var forecasts = new List<object>();

            for (int i = 1; i <= periods; i++)
            {
                DateTime futureDate = lastDate.AddDays(i);

                decimal futureX =
                    (decimal)(futureDate - firstDate).TotalDays;

                decimal rawPrediction =
                    intercept + (slope * futureX);

                // Sales cannot be negative.
                decimal predictedSales =
                    Math.Max(0m, rawPrediction);

                forecasts.Add(new
                {
                    Date = futureDate.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),

                    PredictedSales = Math.Round(predictedSales, 2),

                    WasLimitedToZero = rawPrediction < 0
                });
            }

            return Ok(new
            {
                DatasetId = id,
                HistoricalDays = historicalSales.Count,
                ForecastPeriods = periods,
                Method = "Ordinary Least Squares Linear Regression",
                TrendDirection = trendDirection,
                SlopePerDay = Math.Round(slope, 2),

                HistoricalSales = historicalSales.Select(p => new
                {
                    Date = p.Date.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    TotalSales = p.TotalSales
                }),

                Forecasts = forecasts,

                Note = "This is a baseline trend forecast, not a trained machine-learning model. Validate it against historical data before relying on predictions."
            });
        }
    }
}
