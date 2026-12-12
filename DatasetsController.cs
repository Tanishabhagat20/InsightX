using ClosedXML.Excel;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using InsightX.API.Data;
using InsightX.API.Models;
using System.Linq;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace InsightX.API.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class DatasetsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public DatasetsController(
            AppDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }
        // Validate the simple CSV format supported by current analytics APIs.
        private static async Task<string?> ValidateSimpleCsvAsync(IFormFile file)
        {
            await using var stream = file.OpenReadStream();

            using var reader = new StreamReader(
                stream,
                Encoding.UTF8,
                true
            );

            var headerLine = await reader.ReadLineAsync();

            if (string.IsNullOrWhiteSpace(headerLine))
                return "CSV must contain a header row.";

            if (headerLine.Contains('"'))
                return "Quoted CSV values are not supported in this version.";

            var headers = headerLine.Split(',')
                .Select(h => h.Trim())
                .ToArray();

            if (headers.Length > 100)
                return "Maximum 100 columns allowed.";

            if (headers.Any(string.IsNullOrWhiteSpace))
                return "Column names cannot be empty.";

            if (headers.Distinct(
                StringComparer.OrdinalIgnoreCase).Count() != headers.Length)
                return "Column names must be unique.";

            int rowCount = 0;
            string? line;

            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.Contains('"'))
                    return "Quoted CSV values are not supported.";

                if (line.Split(',').Length != headers.Length)
                    return "Every row must have the same number of columns as the header.";

                rowCount++;

                if (rowCount > 10000)
                    return "Maximum 10,000 data rows allowed.";
            }

            if (rowCount == 0)
                return "CSV must contain at least one data row.";

            return null;
        }

        // GET: api/datasets
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Dataset>>> GetDatasets()
        {
            var userId = GetCurrentUserId();

            var datasets = await _context.Datasets
                .AsNoTracking()
                .Where(dataset => dataset.OwnerId == userId)
                .ToListAsync();

            return Ok(datasets);
        }

        // GET: api/datasets/1
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Dataset>> GetDataset(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
            {
                return NotFound();
            }

            return Ok(dataset);
        }

        // POST: api/datasets
        [HttpPost]
        public async Task<ActionResult<Dataset>> AddDataset(Dataset dataset)
        {
            // Do not trust ownership or storage paths supplied by the client.
            var newDataset = new Dataset
            {
                Name = dataset.Name,
                FileName = dataset.FileName,
                StoredFileName = string.Empty,
                FileType = dataset.FileType,
                UploadedAt = DateTime.UtcNow,
                FileSize = dataset.FileSize,
                OwnerId = GetCurrentUserId()
            };

            _context.Datasets.Add(newDataset);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetDataset),
                new { id = newDataset.Id },
                newDataset
            );
        }

        // POST: api/datasets/upload
        [RequestSizeLimit(11 * 1024 * 1024)]
        [HttpPost("upload")]
        public async Task<ActionResult<Dataset>> UploadCsv(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("Please select a CSV file.");
            }

            if (!Path.GetExtension(file.FileName)
                .Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Only CSV files are allowed.");
            }

            const long maxFileSize = 10 * 1024 * 1024;

            if (file.Length > maxFileSize)
            {
                return BadRequest("File size cannot exceed 10 MB.");
            }
            var validationError =
                await ValidateSimpleCsvAsync(file);

            if (validationError != null)
                return BadRequest(validationError);

            var uploadFolder = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles"
            );

            Directory.CreateDirectory(uploadFolder);

            var storedFileName = $"{Guid.NewGuid():N}.csv";
            var filePath = Path.Combine(uploadFolder, storedFileName);

            await using (var stream = new FileStream(
                filePath, FileMode.CreateNew))
            {
                await file.CopyToAsync(stream);
            }

            var dataset = new Dataset
            {
                Name = Path.GetFileNameWithoutExtension(file.FileName),
                FileName = Path.GetFileName(file.FileName),
                StoredFileName = storedFileName,
                OwnerId = GetCurrentUserId(),
                FileType = "CSV",
                FileSize = file.Length,
                UploadedAt = DateTime.UtcNow
            };

            _context.Datasets.Add(dataset);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetDataset),
                new { id = dataset.Id },
                dataset
            );
        }

        // GET: api/datasets/2/preview
        [HttpGet("{id:int}/preview")]
        public async Task<IActionResult> PreviewCsv(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
            {
                return NotFound("Dataset not found.");
            }

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
            {
                return NotFound("CSV file not found.");
            }

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length == 0)
            {
                return BadRequest("CSV file is empty.");
            }

            var headers = lines[0].Split(',');

            var rows = lines
                .Skip(1)
                .Take(10)
                .Select(line => line.Split(','))
                .ToList();

            return Ok(new
            {
                DatasetId = dataset.Id,
                FileName = dataset.FileName,
                Columns = headers,
                TotalRows = lines.Length - 1,
                Preview = rows
            });
        }

        // GET: api/datasets/2/profile
        [HttpGet("{id:int}/profile")]
        public async Task<IActionResult> ProfileCsv(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length == 0)
                return BadRequest("CSV file is empty.");

            var headers = lines[0].Split(',');
            var dataRows = lines.Skip(1)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Split(','))
                .ToList();

            var profile = new InsightX.API.Models.DataProfile
            {
                TotalRows = dataRows.Count,
                TotalColumns = headers.Length,
                DuplicateRows = dataRows.Count -
    dataRows.Select(row => string.Join(",", row))
    .Distinct()
    .Count()
            };

            for (int column = 0; column < headers.Length; column++)
            {
                var values = dataRows
                    .Where(row => column < row.Length)
                    .Select(row => row[column].Trim())
                    .ToList();

                profile.MissingValues[headers[column]] =
                    values.Count(string.IsNullOrWhiteSpace);

                var numericValues = values
                    .Where(value => double.TryParse(
                        value,
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out _))
                    .Select(value => double.Parse(
                        value,
                        System.Globalization.CultureInfo.InvariantCulture))
                    .ToList();

                profile.ColumnTypes[headers[column]] =
                    numericValues.Count == values.Count && values.Count > 0
                        ? "Numeric"
                        : "Text/Date";

                if (numericValues.Count > 0)
                {
                    profile.NumericStatistics[headers[column] + "_Average"] =
                        numericValues.Average();

                    profile.NumericStatistics[headers[column] + "_Minimum"] =
                        numericValues.Min();

                    profile.NumericStatistics[headers[column] + "_Maximum"] =
                        numericValues.Max();
                }
            }

            return Ok(profile);
        }

        // POST: api/datasets/2/clean
        [HttpPost("{id:int}/clean")]
        public async Task<IActionResult> CleanCsv(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var uploadFolder = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles"
            );

            var originalPath = Path.Combine(
                uploadFolder,
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(originalPath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(originalPath);

            if (lines.Length == 0)
                return BadRequest("CSV file is empty.");

            var header = lines[0];

            var originalRows = lines.Skip(1)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();

            var uniqueRows = originalRows
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var removedDuplicates = originalRows.Count - uniqueRows.Count;

            var cleanedRows = uniqueRows
                .Where(line => line.Split(',').Any(
                    value => !string.IsNullOrWhiteSpace(value)))
                .ToList();

            var emptyRowsRemoved = uniqueRows.Count - cleanedRows.Count;

            var cleanedFileName = $"{Guid.NewGuid():N}_cleaned.csv";
            var cleanedPath = Path.Combine(uploadFolder, cleanedFileName);

            var cleanedContent = new[] { header }
                .Concat(cleanedRows);

            await System.IO.File.WriteAllLinesAsync(
                cleanedPath,
                cleanedContent
            );

            var result = new InsightX.API.Models.CleaningResult
            {
                OriginalRows = originalRows.Count,
                RemainingRows = cleanedRows.Count,
                RemovedDuplicates = removedDuplicates,
                EmptyRowsRemoved = emptyRowsRemoved,
                Message = "Cleaned CSV file created successfully."
            };


            var cleanedDataset = new Dataset
            {
                Name = dataset.Name + " (Cleaned)",
                FileName = Path.GetFileNameWithoutExtension(dataset.FileName)
                           + "_cleaned.csv",
                StoredFileName = cleanedFileName,
                OwnerId = GetCurrentUserId(),
                FileType = dataset.FileType,
                UploadedAt = DateTime.UtcNow,
                FileSize = new FileInfo(cleanedPath).Length
            };

            _context.Datasets.Add(cleanedDataset);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                Result = result,
                CleanedDatasetId = cleanedDataset.Id,
                CleanedFileName = cleanedDataset.FileName,
                Message = "Cleaned dataset saved successfully."
            });

        }

        // POST: api/datasets/{id}/clean-advanced
        [HttpPost("{id:int}/clean-advanced")]
        public async Task<IActionResult> AdvancedCleanCsv(
            int id,
            [FromBody] AdvancedCleaningRequest request)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            string strategy = (request.MissingValueStrategy ?? "keep")
                .Trim()
                .ToLowerInvariant();

            string[] allowedStrategies =
            {
                "keep",
                "remove-row",
                "fill-value",
                "fill-mean"
            };

            if (!allowedStrategies.Contains(strategy))
                return BadRequest("Invalid missing value strategy.");

            if (strategy == "fill-value" &&
                string.IsNullOrWhiteSpace(request.FillValue))
            {
                return BadRequest("Please provide a fill value.");
            }

            var uploadFolder = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles"
            );

            var originalPath = Path.Combine(
                uploadFolder,
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(originalPath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(originalPath);

            if (lines.Length == 0)
                return BadRequest("CSV file is empty.");

            var headers = lines[0].Split(',')
                .Select(h => request.TrimWhitespace ? h.Trim() : h)
                .ToArray();

            var rows = new List<string[]>();

            int emptyRowsRemoved = 0;

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    emptyRowsRemoved++;
                    continue;
                }

                var cells = line.Split(',');

                if (cells.Length > headers.Length)
                {
                    return BadRequest(
                        "A row contains more values than the header columns."
                    );
                }

                var row = new string[headers.Length];

                for (int column = 0; column < headers.Length; column++)
                {
                    string value = column < cells.Length
                        ? cells[column]
                        : "";

                    row[column] = request.TrimWhitespace
                        ? value.Trim()
                        : value;
                }

                rows.Add(row);
            }

            int originalRows = rows.Count;

            // Remove duplicate records.

            int removedDuplicates = 0;

            if (request.RemoveDuplicates)
            {
                var uniqueKeys = new HashSet<string>(
                    StringComparer.Ordinal
                );

                var uniqueRows = new List<string[]>();

                foreach (var row in rows)
                {
                    string key = string.Join("\u001F", row);

                    if (uniqueKeys.Add(key))
                        uniqueRows.Add(row);
                    else
                        removedDuplicates++;
                }

                rows = uniqueRows;
            }

            // Count missing cells before handling them.

            int missingCellsBefore = rows.Sum(
                row => row.Count(string.IsNullOrWhiteSpace)
            );

            int rowsRemovedForMissingValues = 0;
            int missingCellsFilled = 0;

            // Strategy 1: Remove rows containing missing cells.

            if (strategy == "remove-row")
            {
                var validRows = rows
                    .Where(row => !row.Any(
                        string.IsNullOrWhiteSpace))
                    .ToList();

                rowsRemovedForMissingValues =
                    rows.Count - validRows.Count;

                rows = validRows;
            }

            // Strategy 2: Fill missing cells with a fixed value.

            else if (strategy == "fill-value")
            {
                for (int row = 0; row < rows.Count; row++)
                {
                    for (int column = 0;
                         column < headers.Length;
                         column++)
                    {
                        if (string.IsNullOrWhiteSpace(
                            rows[row][column]))
                        {
                            rows[row][column] = request.FillValue;
                            missingCellsFilled++;
                        }
                    }
                }
            }

            // Strategy 3: Fill numeric missing cells using column means.

            else if (strategy == "fill-mean")
            {
                for (int column = 0;
                     column < headers.Length;
                     column++)
                {
                    var numericValues = rows
                        .Where(row =>
                            !string.IsNullOrWhiteSpace(row[column]))
                        .Select(row =>
                        {
                            decimal.TryParse(
                                row[column],
                                NumberStyles.Number,
                                CultureInfo.InvariantCulture,
                                out decimal value
                            );

                            return decimal.TryParse(
                                row[column],
                                NumberStyles.Number,
                                CultureInfo.InvariantCulture,
                                out _)
                                ? (decimal?)value
                                : null;
                        })
                        .Where(value => value.HasValue)
                        .Select(value => value.Value)
                        .ToList();

                    if (numericValues.Count == 0)
                        continue;

                    decimal mean = numericValues.Average();

                    string meanValue = mean.ToString(
                        "0.############################",
                        CultureInfo.InvariantCulture
                    );

                    foreach (var row in rows)
                    {
                        if (string.IsNullOrWhiteSpace(row[column]))
                        {
                            row[column] = meanValue;
                            missingCellsFilled++;
                        }
                    }
                }
            }

            // Final missing-value count.

            int missingCellsRemaining = rows.Sum(
                row => row.Count(string.IsNullOrWhiteSpace)
            );

            // Create a separate cleaned file.

            var cleanedFileName =
                $"{Guid.NewGuid():N}_advanced_cleaned.csv";

            var cleanedPath = Path.Combine(
                uploadFolder,
                cleanedFileName
            );

            var cleanedLines = new List<string>();

            cleanedLines.Add(string.Join(",", headers));

            cleanedLines.AddRange(
                rows.Select(row => string.Join(",", row))
            );

            await System.IO.File.WriteAllLinesAsync(
                cleanedPath,
                cleanedLines
            );

            var cleanedDataset = new Dataset
            {
                Name = dataset.Name + " (Advanced Cleaned)",

                FileName =
                    Path.GetFileNameWithoutExtension(dataset.FileName)
                    + "_advanced_cleaned.csv",

                StoredFileName = cleanedFileName,

                FileType = "CSV (Advanced Cleaned)",

                UploadedAt = DateTime.UtcNow,

                FileSize = new FileInfo(cleanedPath).Length,

                OwnerId = GetCurrentUserId()
            };

            try
            {
                _context.Datasets.Add(cleanedDataset);
                await _context.SaveChangesAsync();
            }
            catch
            {
                System.IO.File.Delete(cleanedPath);
                throw;
            }

            return Ok(new
            {
                CleanedDatasetId = cleanedDataset.Id,

                CleanedDatasetName = cleanedDataset.Name,

                CleanedFileName = cleanedDataset.FileName,

                Result = new
                {
                    OriginalRows = originalRows,

                    RemainingRows = rows.Count,

                    EmptyRowsRemoved = emptyRowsRemoved,

                    RemovedDuplicates = removedDuplicates,

                    RowsRemovedForMissingValues =
                        rowsRemovedForMissingValues,

                    MissingCellsBefore = missingCellsBefore,

                    MissingCellsFilled = missingCellsFilled,

                    MissingCellsRemaining = missingCellsRemaining,

                    MissingValueStrategy = strategy
                },

                Message = "Advanced data cleaning completed successfully."
            });
        }

        // GET: api/datasets/2/analytics
        [HttpGet("{id:int}/analytics")]
        public async Task<IActionResult> GetAnalytics(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int salesIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals("Sales", StringComparison.OrdinalIgnoreCase)
            );

            int quantityIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals("Quantity", StringComparison.OrdinalIgnoreCase)
            );

            if (salesIndex == -1 || quantityIndex == -1)
                return BadRequest("CSV must contain Sales and Quantity columns.");

            var salesValues = new List<decimal>();
            var quantityValues = new List<decimal>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                if (values.Length <= Math.Max(salesIndex, quantityIndex))
                    continue;

                if (!decimal.TryParse(
                    values[salesIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal sale))
                    continue;

                if (!decimal.TryParse(
                    values[quantityIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal quantity))
                    continue;

                salesValues.Add(sale);
                quantityValues.Add(quantity);
            }

            if (salesValues.Count == 0)
                return BadRequest("No valid numeric sales records found.");

            var result = new InsightX.API.Models.AnalyticsResult
            {
                TotalRecords = salesValues.Count,
                TotalSales = salesValues.Sum(),
                TotalQuantity = quantityValues.Sum(),
                AverageSale = salesValues.Average(),
                HighestSale = salesValues.Max(),
                LowestSale = salesValues.Min()
            };

            return Ok(result);
        }

        // GET: api/datasets/2/charts
        [HttpGet("{id:int}/charts")]
        public async Task<IActionResult> GetCharts(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int dateIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals("Date", StringComparison.OrdinalIgnoreCase)
            );

            int categoryIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals("Category", StringComparison.OrdinalIgnoreCase)
            );

            int salesIndex = Array.FindIndex(
                headers,
                h => h.Trim().Equals("Sales", StringComparison.OrdinalIgnoreCase)
            );

            if (dateIndex == -1 || categoryIndex == -1 || salesIndex == -1)
                return BadRequest("CSV must contain Date, Category and Sales columns.");

            var records = new List<(string Category, decimal Sales, DateTime? Date)>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                if (values.Length <= Math.Max(dateIndex, Math.Max(categoryIndex, salesIndex)))
                    continue;

                if (!decimal.TryParse(
                    values[salesIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal sale))
                    continue;

                string category = values[categoryIndex].Trim();

                if (string.IsNullOrWhiteSpace(category))
                    category = "Uncategorized";

                DateTime? date = null;

                if (DateTime.TryParse(
                    values[dateIndex].Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedDate))
                {
                    date = parsedDate.Date;
                }

                records.Add((category, sale, date));
            }

            if (records.Count == 0)
                return BadRequest("No valid sales records found.");

            var result = new InsightX.API.Models.ChartAnalyticsResult
            {
                SalesByCategory = records
                    .GroupBy(r => r.Category)
                    .Select(g => new InsightX.API.Models.CategorySalesResult
                    {
                        Category = g.Key,
                        TotalSales = g.Sum(r => r.Sales)
                    })
                    .OrderByDescending(x => x.TotalSales)
                    .ToList(),

                SalesByDate = records
                    .Where(r => r.Date.HasValue)
                    .GroupBy(r => r.Date.Value)
                    .Select(g => new InsightX.API.Models.DailySalesResult
                    {
                        Date = g.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        TotalSales = g.Sum(r => r.Sales)
                    })
                    .OrderBy(x => x.Date)
                    .ToList()
            };

            return Ok(result);
        }

        // GET: api/datasets/2/filter
        [HttpGet("{id:int}/filter")]
        public async Task<IActionResult> FilterDataset(
            int id,
            [FromQuery] string? category,
            [FromQuery] DateTime? startDate,
            [FromQuery] DateTime? endDate)
        {
            if (startDate.HasValue && endDate.HasValue &&
                startDate.Value.Date > endDate.Value.Date)
            {
                return BadRequest("Start date cannot be after end date.");
            }

            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int dateIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Date", StringComparison.OrdinalIgnoreCase));

            int productIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Product", StringComparison.OrdinalIgnoreCase));

            int categoryIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Category", StringComparison.OrdinalIgnoreCase));

            int salesIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Sales", StringComparison.OrdinalIgnoreCase));

            int quantityIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Quantity", StringComparison.OrdinalIgnoreCase));

            if (dateIndex == -1 || productIndex == -1 ||
                categoryIndex == -1 || salesIndex == -1 ||
                quantityIndex == -1)
            {
                return BadRequest(
                    "CSV must contain Date, Product, Category, Sales and Quantity columns."
                );
            }

            var filteredRows = new List<InsightX.API.Models.FilteredSalesRow>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                if (values.Length <= Math.Max(
                    dateIndex,
                    Math.Max(productIndex,
                    Math.Max(categoryIndex,
                    Math.Max(salesIndex, quantityIndex)))))
                {
                    continue;
                }

                if (!DateTime.TryParse(
                    values[dateIndex].Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedDate))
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

                if (!decimal.TryParse(
                    values[quantityIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal quantity))
                {
                    continue;
                }

                string rowCategory = values[categoryIndex].Trim();

                if (!string.IsNullOrWhiteSpace(category) &&
                    !rowCategory.Equals(
                        category.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (startDate.HasValue &&
                    parsedDate.Date < startDate.Value.Date)
                {
                    continue;
                }

                if (endDate.HasValue &&
                    parsedDate.Date > endDate.Value.Date)
                {
                    continue;
                }

                filteredRows.Add(new InsightX.API.Models.FilteredSalesRow
                {
                    Date = parsedDate.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture),
                    Product = values[productIndex].Trim(),
                    Category = rowCategory,
                    Sales = sales,
                    Quantity = quantity
                });
            }

            var result = new InsightX.API.Models.DatasetFilterResult
            {
                MatchingRows = filteredRows.Count,
                TotalSales = filteredRows.Sum(r => r.Sales),
                TotalQuantity = filteredRows.Sum(r => r.Quantity),
                AverageSale = filteredRows.Count > 0
                    ? filteredRows.Average(r => r.Sales)
                    : 0,
                AppliedCategory = category,
                StartDate = startDate,
                EndDate = endDate,
                Rows = filteredRows
            };

            return Ok(result);
        }

        // GET: api/datasets/2/download
        [HttpGet("{id:int}/download")]
        public async Task<IActionResult> DownloadDataset(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            if (string.IsNullOrWhiteSpace(dataset.StoredFileName))
                return NotFound("No uploaded file is available for this dataset.");

            var safeStoredFileName = Path.GetFileName(dataset.StoredFileName);

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                safeStoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("Dataset file not found.");

            var downloadName = string.IsNullOrWhiteSpace(dataset.FileName)
                ? $"dataset-{dataset.Id}.csv"
                : Path.GetFileName(dataset.FileName);

            return PhysicalFile(
                filePath,
                "text/csv",
                downloadName
            );
        }

        // GET: api/datasets/2/anomalies
        [HttpGet("{id:int}/anomalies")]
        public async Task<IActionResult> DetectAnomalies(int id)
        {
            var dataset = await FindOwnedDatasetAsync(id);

            if (dataset == null)
                return NotFound("Dataset not found.");

            var filePath = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles",
                dataset.StoredFileName
            );

            if (!System.IO.File.Exists(filePath))
                return NotFound("CSV file not found.");

            var lines = await System.IO.File.ReadAllLinesAsync(filePath);

            if (lines.Length < 2)
                return BadRequest("Dataset has no data rows.");

            var headers = lines[0].Split(',');

            int dateIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Date", StringComparison.OrdinalIgnoreCase));

            int productIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Product", StringComparison.OrdinalIgnoreCase));

            int categoryIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Category", StringComparison.OrdinalIgnoreCase));

            int salesIndex = Array.FindIndex(headers,
                h => h.Trim().Equals("Sales", StringComparison.OrdinalIgnoreCase));

            if (dateIndex == -1 || productIndex == -1 ||
                categoryIndex == -1 || salesIndex == -1)
            {
                return BadRequest(
                    "CSV must contain Date, Product, Category and Sales columns.");
            }

            var records = new List<InsightX.API.Models.SalesAnomaly>();

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var values = line.Split(',');

                int requiredIndex = Math.Max(
                    dateIndex,
                    Math.Max(productIndex, Math.Max(categoryIndex, salesIndex))
                );

                if (values.Length <= requiredIndex)
                    continue;

                if (!decimal.TryParse(
                    values[salesIndex].Trim(),
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal sale))
                {
                    continue;
                }

                records.Add(new InsightX.API.Models.SalesAnomaly
                {
                    Date = values[dateIndex].Trim(),
                    Product = values[productIndex].Trim(),
                    Category = values[categoryIndex].Trim(),
                    Sales = sale
                });
            }

            if (records.Count < 4)
                return BadRequest("At least four valid sales records are required.");

            var sortedSales = records
                .Select(r => r.Sales)
                .OrderBy(s => s)
                .ToList();

            decimal CalculatePercentile(decimal percentile)
            {
                decimal position = (sortedSales.Count - 1) * percentile;

                int lowerIndex = (int)decimal.Floor(position);
                int upperIndex = (int)decimal.Ceiling(position);

                decimal fraction = position - lowerIndex;

                return sortedSales[lowerIndex] +
                    (sortedSales[upperIndex] - sortedSales[lowerIndex]) * fraction;
            }

            decimal q1 = CalculatePercentile(0.25m);
            decimal q3 = CalculatePercentile(0.75m);

            decimal iqr = q3 - q1;

            decimal lowerBound = q1 - (1.5m * iqr);
            decimal upperBound = q3 + (1.5m * iqr);

            var anomalies = records
                .Where(r => r.Sales < lowerBound || r.Sales > upperBound)
                .ToList();

            var result = new InsightX.API.Models.AnomalyResult
            {
                TotalRecords = records.Count,
                Q1 = q1,
                Q3 = q3,
                IQR = iqr,
                LowerBound = lowerBound,
                UpperBound = upperBound,
                AnomalyCount = anomalies.Count,
                Anomalies = anomalies
            };

            return Ok(result);
        }

        // POST: api/datasets/upload-excel
        [RequestSizeLimit(11 * 1024 * 1024)]
        [HttpPost("upload-excel")]
        public async Task<ActionResult<Dataset>> UploadExcel(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Please select an Excel file.");

            if (!Path.GetExtension(file.FileName)
                .Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Only .xlsx Excel files are supported.");
            }

            const long maxFileSize = 10 * 1024 * 1024;

            if (file.Length > maxFileSize)
                return BadRequest("File size cannot exceed 10 MB.");

            string csvContent;

            try
            {
                using var workbook = new XLWorkbook(file.OpenReadStream());

                var worksheet = workbook.Worksheets.FirstOrDefault();

                if (worksheet == null)
                    return BadRequest("Excel workbook has no worksheets.");

                var usedRange = worksheet.RangeUsed();

                if (usedRange == null)
                    return BadRequest("Excel worksheet is empty.");

                int lastRow =
                    usedRange.RangeAddress.LastAddress.RowNumber;

                int lastColumn =
                    usedRange.RangeAddress.LastAddress.ColumnNumber;

                if (lastRow > 10001 || lastColumn > 100)
                {
                    return BadRequest(
                        "Excel file is limited to 10,000 rows and 100 columns."
                    );
                }

                if (string.IsNullOrWhiteSpace(
                    worksheet.Cell(1, 1).GetString()))
                {
                    return BadRequest(
                        "Column headers must start in cell A1."
                    );
                }

                var csvLines = new List<string>();

                for (int row = 1; row <= lastRow; row++)
                {
                    var values = new List<string>();

                    for (int col = 1; col <= lastColumn; col++)
                    {
                        var cell = worksheet.Cell(row, col);

                        string value;

                        if (cell.DataType == XLDataType.DateTime)
                        {
                            value = cell.GetDateTime().ToString(
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture
                            );
                        }
                        else
                        {
                            value = cell.GetString();
                        }

                        if (value.Contains(',') ||
                            value.Contains('"') ||
                            value.Contains('\r') ||
                            value.Contains('\n'))
                        {
                            return BadRequest(
                                $"Cell {cell.Address} contains a comma, quote or line break. " +
                                "This version requires simple cell values."
                            );
                        }

                        values.Add(value);
                    }

                    if (values.All(string.IsNullOrWhiteSpace))
                        continue;

                    csvLines.Add(string.Join(",", values));
                }

                if (csvLines.Count < 2)
                    return BadRequest("Excel file must contain headers and data rows.");

                csvContent = string.Join(Environment.NewLine, csvLines);
            }
            catch (Exception)
            {
                return BadRequest(
                    "Unable to read this Excel file. Please check that it is a valid .xlsx workbook."
                );
            }

            var csvBytes = Encoding.UTF8.GetBytes(csvContent);

            var uploadFolder = Path.Combine(
                AppDataPaths.Root(_environment),
                "UploadedFiles"
            );

            Directory.CreateDirectory(uploadFolder);

            var storedFileName = $"{Guid.NewGuid():N}.csv";

            var filePath = Path.Combine(
                uploadFolder,
                storedFileName
            );

            await System.IO.File.WriteAllBytesAsync(filePath, csvBytes);

            var baseName = Path.GetFileNameWithoutExtension(file.FileName);

            var dataset = new Dataset
            {
                Name = baseName,
                FileName = baseName + ".csv",
                StoredFileName = storedFileName,
                OwnerId = GetCurrentUserId(),
                FileType = "XLSX converted to CSV",
                UploadedAt = DateTime.UtcNow,
                FileSize = csvBytes.LongLength
            };

            _context.Datasets.Add(dataset);

            await _context.SaveChangesAsync();

            return Ok(dataset);
        }

        // Returns the authenticated user's ID from the Identity cookie.
        private string GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new UnauthorizedAccessException(
                    "The authenticated user ID could not be determined.");
        }

        // Only returns a dataset when it belongs to the current user.
        private Task<Dataset?> FindOwnedDatasetAsync(int id)
        {
            var userId = GetCurrentUserId();

            return _context.Datasets.FirstOrDefaultAsync(
                dataset => dataset.Id == id && dataset.OwnerId == userId);
        }



    }
}
