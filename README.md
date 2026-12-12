# InsightX – Business Intelligence & Data Analytics Platform

InsightX is a full-stack data analytics platform built with ASP.NET Core and C#.

It allows users to upload datasets, examine data quality, perform data cleaning, analyze business performance and explore analytical insights through an interactive dashboard.

## Features

- User registration and authentication
- User-specific dataset ownership
- CSV and Excel (.xlsx) uploads
- Dataset preview and profiling
- Missing-value and duplicate detection
- Basic and advanced data cleaning
- Business KPI calculations
- Category and date-based filtering
- Interactive charts using Chart.js
- Sales anomaly detection
- Customer segmentation using median-based rules
- Sales forecasting using linear regression
- Rule-based natural-language data assistant
- CSV download

## Technology Stack

| Area | Technology |
|---|---|
| Backend | ASP.NET Core Web API |
| Programming Language | C# |
| Database | SQLite |
| ORM | Entity Framework Core |
| Authentication | ASP.NET Core Identity |
| Excel Processing | ClosedXML |
| Frontend | HTML, CSS, JavaScript |
| Data Visualization | Chart.js |
| API Documentation | OpenAPI |

## Project Structure

```text
InsightX.API/
├── Controllers/
├── Data/
├── Models/
├── Migrations/
├── UploadedFiles/
├── wwwroot/
│   ├── index.html
│   ├── insights.js
│   ├── advanced-cleaning.js
│   └── advanced-analytics.js
├── Program.cs
├── appsettings.json
└── InsightX.API.csproj
```

## Run Locally

### Requirements

- .NET 10 SDK
- Visual Studio 2026 or a compatible .NET IDE

### Steps

1. Clone this repository.
2. Open the project folder.
3. Restore NuGet packages.

```bash
dotnet restore
```

4. Apply database migrations.

```bash
dotnet ef database update
```

5. Run the application.

```bash
dotnet run
```

6. Open the local URL displayed in the terminal.

## Analytics Methods

- Customer segmentation: Median-based spending and purchase-frequency classification.
- Sales forecasting: Ordinary Least Squares linear regression.
- Anomaly detection: Interquartile Range (IQR).
- Data profiling: Missing values, duplicate rows and column statistics.

## Security

The project uses ASP.NET Core Identity, authenticated API endpoints and dataset ownership checks.

The repository excludes local databases, uploaded datasets and development secrets.

## Project Status

Developed as a portfolio project to demonstrate full-stack development, database management and data analytics concepts.

Further improvements, testing and deployment work are ongoing.

## Author

InsightX – Personal Software Development Project
## Screenshots

### Main Dashboard
![InsightX Dashboard](docs/screenshots/01-dashboard.png)

### Data Quality Overview
![Data Quality](docs/screenshots/02-data-quality.png)

### Advanced Data Cleaning
![Advanced Cleaning](docs/screenshots/03-advanced-cleaning.png)

### Advanced Analytics
![Advanced Analytics](docs/screenshots/04-advanced-analytics.png)

### InsightX Assistant
![InsightX Assistant](docs/screenshots/05-data-assistant.png)

## System Architecture

InsightX follows a layered architecture where the frontend communicates with ASP.NET Core Web APIs, which handle authentication, dataset processing and analytics.

```mermaid
flowchart TD
    U[User] --> UI[Browser Dashboard]

    UI --> FE[HTML CSS JavaScript]
    FE --> CH[Chart.js Visualizations]

    FE --> API[ASP.NET Core Web API]

    API --> AUTH[ASP.NET Core Identity]
    API --> SEC[Authentication and Authorization]

    SEC --> DC[Datasets Controller]
    SEC --> AC[Advanced Analytics Controller]
    SEC --> IC[Insights Controller]

    DC --> OWN[Dataset Ownership Validation]
    AC --> OWN
    IC --> OWN

    OWN --> DB[(SQLite Database)]
    OWN --> FS[(Uploaded File Storage)]

    DC --> PROC[Data Processing]
    AC --> ANALYTICS[Advanced Analytics]
    IC --> QA[Rule-Based Data Assistant]

    PROC --> DB
    ANALYTICS --> DB
    QA --> DB
```

### Main Architecture Components

| Component | Responsibility |
|---|---|
| Frontend | Dashboard, login and registration |
| ASP.NET Core API | Handles application requests |
| Identity | User registration and authentication |
| Entity Framework Core | Database operations |
| SQLite | Stores users and dataset metadata |
| File Storage | Stores uploaded and processed datasets |
| Analytics Controllers | Performs profiling, cleaning and analysis |
| Chart.js | Displays analytical visualizations |

### Data Analytics Methods

- **Data Profiling:** Missing values, duplicates and column statistics.
- **Anomaly Detection:** Interquartile Range (IQR).
- **Customer Segmentation:** Median-based classification.
- **Sales Forecasting:** Linear Regression.
- **Natural Language Insights:** Rule-based question answering.

### Security Architecture

InsightX uses authenticated API endpoints and dataset ownership validation to restrict access to each user's datasets.

## API Documentation

InsightX exposes RESTful APIs for authentication, dataset management, data processing and advanced analytics.

### 1. Authentication APIs

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/auth/register` | Register a new user |
| POST | `/api/auth/login` | Authenticate a user |
| GET | `/api/auth/manage/info` | Retrieve logged-in user information |
| POST | `/api/auth/logout` | Log out the current user |

### 2. Dataset Management APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/datasets` | Retrieve the user's datasets |
| GET | `/api/datasets/{id}` | Retrieve a specific dataset |
| POST | `/api/datasets` | Create dataset metadata |
| POST | `/api/datasets/upload` | Upload a CSV file |
| POST | `/api/datasets/upload-excel` | Upload an Excel file |

### 3. Data Processing APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/datasets/{id}/preview` | Preview dataset records |
| GET | `/api/datasets/{id}/profile` | Generate a data quality profile |
| POST | `/api/datasets/{id}/clean` | Remove duplicate and empty rows |
| POST | `/api/datasets/{id}/clean-advanced` | Apply advanced cleaning strategies |
| GET | `/api/datasets/{id}/download` | Download the processed dataset |

### 4. Business Analytics APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/datasets/{id}/analytics` | Calculate business KPIs |
| GET | `/api/datasets/{id}/charts` | Generate chart analytics |
| GET | `/api/datasets/{id}/filter` | Filter records by category and date |
| GET | `/api/datasets/{id}/anomalies` | Detect sales anomalies |
| GET | `/api/datasets/{id}/customer-segments` | Perform customer segmentation |
| GET | `/api/datasets/{id}/forecast` | Generate sales forecasts |
| POST | `/api/datasets/{id}/ask` | Ask natural-language questions about a dataset |

### 5. Example API Requests

**Retrieve datasets**

```http
GET /api/datasets
```

**Generate sales analytics**

```http
GET /api/datasets/2/analytics
```

**Generate a seven-day forecast**

```http
GET /api/datasets/2/forecast?periods=7
```

**Ask a question about a dataset**

```http
POST /api/datasets/2/ask
Content-Type: application/json

{
  "question": "Which category has the highest sales?"
}
```

### 6. API Security

- ASP.NET Core Identity handles user authentication.
- Cookie-based authentication is used for browser sessions.
- Dataset endpoints require authentication.
- Dataset ownership checks restrict access to the owner's records.
- Upload endpoints validate supported file formats and file sizes.

## Testing and Validation

The following areas are included in the project testing plan:

| Area | Test |
|---|---|
| Authentication | Registration, login and logout |
| Authorization | Unauthenticated API access |
| Dataset Security | User-specific dataset access |
| File Upload | CSV and Excel upload |
| Data Profiling | Missing values and duplicate detection |
| Data Cleaning | Duplicate removal and missing-value handling |
| Analytics | Sales KPIs and category analysis |
| Forecasting | Historical sales and future predictions |
| Insights Assistant | Dataset-specific questions |
| API Validation | Invalid file and request handling |

## Known Limitations

- CSV processing currently supports simple comma-separated values; quoted fields containing commas require a more advanced parser.
- Customer segmentation currently uses median-based classification rules.
- Sales forecasting currently uses linear regression as a baseline method.
- The natural-language assistant uses rule-based question matching rather than a generative AI model.
- Cloudflare Quick Tunnels provide temporary demonstration URLs, not permanent hosting.
- Production deployment requires further security, monitoring and infrastructure improvements.

## Future Enhancements

- Machine-learning-based customer segmentation.
- Advanced forecasting models and backtesting.
- Generative AI integration for flexible data questions.
- Automated unit and integration testing.
- Improved CSV parsing and data validation.
- Permanent cloud deployment and monitoring.
