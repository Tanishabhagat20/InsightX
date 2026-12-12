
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
    public class InsightsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public InsightsController(
            AppDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        public class InsightQuestionRequest
        {
            public string Question { get; set; } = string.Empty;
        }

        private sealed record SalesRow(
            string Product,
            string Category,
            decimal Sales,
            decimal? Quantity,
            DateTime? Date
        );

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

        private static bool ContainsAny(
            string question,
            params string[] words)
        {
            return words.Any(word =>
                question.Contains(
                    word,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static string FormatMoney(decimal amount)
        {
            return "₹" + amount.ToString(
                "N2",
                CultureInfo.InvariantCulture);
        }

        // POST: api/datasets/2/ask
        [HttpPost("{id:int}/ask")]
        public async Task<IActionResult> AskQuestion(
            int id,
            [FromBody] InsightQuestionRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Question))
            {
                return BadRequest("Please enter a question.");
            }

            if (request.Question.Length > 300)
            {
                return BadRequest(
                    "Question cannot exceed 300 characters.");
            }

            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                Path.GetFileName(dataset.StoredFileName)
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("Dataset file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            // Read column positions.

            var headers = lines[0].Split(',');

            int GetColumn(string name)
            {
                return Array.FindIndex(
                    headers,
                    h => h.Trim().Equals(
                        name,
                        StringComparison.OrdinalIgnoreCase));
            }

            int salesIndex = GetColumn("Sales");
            int productIndex = GetColumn("Product");
            int categoryIndex = GetColumn("Category");
            int quantityIndex = GetColumn("Quantity");
            int dateIndex = GetColumn("Date");

            if (salesIndex == -1)
                return BadRequest("Dataset must contain a Sales column.");

            // Read actual dataset records.

            var records = new List<SalesRow>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                if (values.Length <= salesIndex)
                    continue;

                if (!decimal.TryParse(
                    values[salesIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal sales))
                {
                    continue;
                }

                string product =
                    productIndex >= 0 && productIndex < values.Length
                        ? values[productIndex].Trim()
                        : "Unknown";

                string category =
                    categoryIndex >= 0 && categoryIndex < values.Length
                        ? values[categoryIndex].Trim()
                        : "Uncategorized";

                decimal? quantity = null;

                if (quantityIndex >= 0 &&
                    quantityIndex < values.Length &&
                    decimal.TryParse(
                        values[quantityIndex].Trim(),
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out decimal parsedQuantity))
                {
                    quantity = parsedQuantity;
                }

                DateTime? date = null;

                if (dateIndex >= 0 &&
                    dateIndex < values.Length &&
                    DateTime.TryParse(
                        values[dateIndex].Trim(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateTime parsedDate))
                {
                    date = parsedDate.Date;
                }

                records.Add(new SalesRow(
                    product,
                    string.IsNullOrWhiteSpace(category)
                        ? "Uncategorized" : category,
                    sales,
                    quantity,
                    date
                ));
            }

            if (records.Count == 0)
                return BadRequest("No valid sales records found.");

            // Understand the user's question.

            string question = request.Question
                .Trim()
                .ToLowerInvariant();

            string intent;
            string answer;
            object evidence;

            // 1. Overall summary

            if (ContainsAny(
                question,
                "summary",
                "overview",
                "summarize"))
            {
                var topCategory = records
                    .GroupBy(r => r.Category)
                    .Select(g => new
                    {
                        Category = g.Key,
                        Sales = g.Sum(r => r.Sales)
                    })
                    .OrderByDescending(x => x.Sales)
                    .First();

                var topProduct = records
                    .Where(r => r.Product != "Unknown")
                    .GroupBy(r => r.Product)
                    .Select(g => new
                    {
                        Product = g.Key,
                        Sales = g.Sum(r => r.Sales)
                    })
                    .OrderByDescending(x => x.Sales)
                    .FirstOrDefault();

                intent = "Dataset Summary";

                answer =
                    $"Your dataset contains {records.Count} valid records " +
                    $"with total sales of {FormatMoney(records.Sum(r => r.Sales))}. " +
                    $"The average sale is {FormatMoney(records.Average(r => r.Sales))}. " +
                    $"The leading category is {topCategory.Category}. " +
                    (topProduct == null
                        ? ""
                        : $"The leading product by revenue is {topProduct.Product}.");

                evidence = new
                {
                    TotalRecords = records.Count,
                    TotalSales = records.Sum(r => r.Sales),
                    AverageSale = records.Average(r => r.Sales),
                    LeadingCategory = topCategory.Category,
                    LeadingProduct = topProduct?.Product
                };
            }

            // 2. Category performance

            else if (ContainsAny(
                question,
                "category",
                "categories"))
            {
                var categorySales = records
                    .GroupBy(r => r.Category)
                    .Select(g => new
                    {
                        Category = g.Key,
                        TotalSales = g.Sum(r => r.Sales),
                        RecordCount = g.Count()
                    })
                    .OrderByDescending(x => x.TotalSales)
                    .ToList();

                var best = categorySales.First();

                intent = "Category Analysis";

                answer =
                    $"{best.Category} is the highest-revenue category, " +
                    $"with sales of {FormatMoney(best.TotalSales)}.";

                evidence = categorySales;
            }

            // 3. Product performance

            else if (ContainsAny(
                question,
                "product",
                "best seller",
                "best-selling",
                "best selling"))
            {
                var productSales = records
                    .Where(r => r.Product != "Unknown")
                    .GroupBy(r => r.Product)
                    .Select(g => new
                    {
                        Product = g.Key,
                        TotalSales = g.Sum(r => r.Sales),
                        PurchaseCount = g.Count()
                    })
                    .OrderByDescending(x => x.TotalSales)
                    .ToList();

                if (productSales.Count == 0)
                {
                    return BadRequest(
                        "Product information is unavailable.");
                }

                var best = productSales.First();

                intent = "Product Analysis";

                answer =
                    $"{best.Product} generated the highest revenue, " +
                    $"totalling {FormatMoney(best.TotalSales)}.";

                evidence = productSales.Take(10);
            }

            // 4. Sales trend

            else if (ContainsAny(
                question,
                "trend",
                "over time",
                "increasing",
                "decreasing",
                "daily"))
            {
                var dailySales = records
                    .Where(r => r.Date.HasValue)
                    .GroupBy(r => r.Date!.Value)
                    .Select(g => new
                    {
                        Date = g.Key,
                        Sales = g.Sum(r => r.Sales)
                    })
                    .OrderBy(x => x.Date)
                    .ToList();

                if (dailySales.Count < 2)
                {
                    return BadRequest(
                        "At least two different dates are required.");
                }

                decimal difference =
                    dailySales.Last().Sales - dailySales.First().Sales;

                string direction =
                    difference > 0 ? "increasing" :
                    difference < 0 ? "decreasing" :
                    "stable";

                intent = "Sales Trend";

                answer =
                    $"Sales are {direction} between the first and " +
                    $"last recorded dates. The difference is " +
                    $"{FormatMoney(Math.Abs(difference))}.";

                evidence = dailySales.Select(x => new
                {
                    Date = x.Date.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    TotalSales = x.Sales
                });
            }

            // 5. Quantity sold

            else if (ContainsAny(
                question,
                "quantity",
                "units sold",
                "how many units",
                "items sold"))
            {
                var quantities = records
                    .Where(r => r.Quantity.HasValue)
                    .ToList();

                if (quantities.Count == 0)
                {
                    return BadRequest(
                        "Quantity information is unavailable.");
                }

                intent = "Quantity Analysis";

                decimal totalQuantity =
                    quantities.Sum(r => r.Quantity!.Value);

                answer =
                    $"The total quantity sold is {totalQuantity:N2} units.";

                evidence = new
                {
                    TotalQuantity = totalQuantity,
                    ValidRecords = quantities.Count
                };
            }

            // 6. Average sales

            else if (ContainsAny(
                question,
                "average",
                "mean",
                "avg"))
            {
                decimal average = records.Average(r => r.Sales);

                intent = "Average Sales";

                answer =
                    $"The average sale across {records.Count} records " +
                    $"is {FormatMoney(average)}.";

                evidence = new
                {
                    AverageSale = average,
                    TotalRecords = records.Count
                };
            }

            // 7. Highest individual sale

            else if (ContainsAny(
                question,
                "highest sale",
                "largest sale",
                "biggest sale",
                "maximum sale",
                "maximum transaction"))
            {
                var highest = records.OrderByDescending(
                    r => r.Sales).First();

                intent = "Highest Transaction";

                answer =
                    $"The highest individual sale is " +
                    $"{FormatMoney(highest.Sales)} for {highest.Product}.";

                evidence = highest;
            }

            // 8. Lowest individual sale

            else if (ContainsAny(
                question,
                "lowest sale",
                "smallest sale",
                "minimum sale",
                "lowest transaction"))
            {
                var lowest = records.OrderBy(
                    r => r.Sales).First();

                intent = "Lowest Transaction";

                answer =
                    $"The lowest individual sale is " +
                    $"{FormatMoney(lowest.Sales)} for {lowest.Product}.";

                evidence = lowest;
            }

            // 9. Record count

            else if (ContainsAny(
                question,
                "how many records",
                "number of records",
                "total records",
                "how many rows",
                "record count"))
            {
                intent = "Record Count";

                answer =
                    $"Your dataset contains {records.Count} valid sales records.";

                evidence = new
                {
                    TotalRecords = records.Count
                };
            }

            // Unsupported question

            else
            {
                intent = "Unsupported Question";

                answer =
                    "I could not identify the type of analysis requested. " +
                    "Try asking about total sales, average sales, " +
                    "products, categories, quantities, sales trends or records.";

                evidence = new
                {
                    SupportedTopics = new[]
                    {
                        "Dataset summary",
                        "Total and average sales",
                        "Highest and lowest sale",
                        "Product performance",
                        "Category performance",
                        "Sales trends",
                        "Quantity sold",
                        "Record count"
                    }
                };
            }

            return Ok(new
            {
                DatasetId = id,
                Question = request.Question,
                Intent = intent,
                Answer = answer,
                Evidence = evidence,
                GeneratedAt = DateTime.UtcNow,
                Note = "Answer calculated from the selected dataset. " +
                       "This version uses rule-based question matching."
            });
        }
    }
}
