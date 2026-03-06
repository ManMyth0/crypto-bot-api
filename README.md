# Crypto Bot API

**Version: 1.0.0**

Currently an API service that integrates with the Coinbase Advanced Trade API to access cryptocurrency account information and perform trading operations.

## Features

- Optional Position Management System
  - Track open and closed positions
  - Calculate P&L and commission tracking
  - Support for partial position closure
  - Filtered indexes for efficient position queries
  - Optional position tracking for simple trading scenarios
  - Support for "BUY" position type for non-strategic purchases
- Optional Product Information Management
  - Efficient caching with 24-hour refresh
  - Automatic startup initialization
  - Graceful handling of API failures
  - Real-time product status tracking
- Order Validation System
  - Comprehensive pre-trade validation
  - Trading status verification
  - Base size and minimum funds validation
  - Warning-based validation responses
- Structured responses using DTOs
- Retrieve account information from Coinbase
- Support for finding accounts with positive balances
- Properly formatted JWT claims for Coinbase compatibility
- Sophisticated rate limiting with exponential backoff and retry logic
- Authentication with Coinbase Advanced Trade API using Ed25519 JWT signing

## Getting Started

### Prerequisites

- .NET 9.0 or higher
- Coinbase Advanced Trade API credentials (API Key ID and Secret)
  - Sign in to Coinbase and visit the Coinbase Developer Platform API key page: [https://portal.cdp.coinbase.com/projects/api-keys](https://portal.cdp.coinbase.com/projects/api-keys)
  - Create or select an API key and use the values from **Secret API Key** for `ApiKeyId` and `ApiSecret`
- PostgreSQL database

### Configuration

The API uses user secrets for configuration. You'll need to set up the following secrets:

```json
{
  "PostgresLocalDatabaseConnection": "Host=localhost;Port=5432;Database=YOUR_POSTGRES_DATABASE;Username=postgres;Password=YOUR_POSTGRES_DATABASE_PASSWORD",
  "CoinbaseApi": {
    "baseUrl": "https://api.coinbase.com",
    "ApiKeyId": "YOUR_API_KEY_ID",
    "ApiSecret": "YOUR_API_SECRET",
    "Sandbox": {
      "Enabled": false // Explicitly set to false. Change to true for sandbox mode.
    }
  },
  "OmsFeature": {
    "DefaultTrackingMode": "none",
    "PersistenceProvider": "auto" // auto | database | memory
  }
}
```

1. Replace `YOUR_POSTGRES_DATABASE` and `YOUR_POSTGRES_DATABASE_PASSWORD` with your Postgres credentials.
2. Replace `YOUR_API_KEY_ID` and `YOUR_API_SECRET` with your Coinbase Advanced API credentials.

OMS ( Order Management System ) persistence notes:

- `auto` (recommended default): uses database when connection string exists, otherwise memory
- `database`: prefers DB persistence
- `memory`: in-memory only (does not persist across restart)

### Sandbox Mode

The API supports Coinbase's sandbox environment for testing purposes. To enable sandbox mode:

1. No authentication is required in sandbox mode
2. Set `"Sandbox": { "Enabled": true }` in your secrets configuration
3. Sandbox provides standardized test responses for order creation and management
4. The API will automatically switch to use sandbox endpoints (`https://api-sandbox.coinbase.com`)

**Sandbox Limitations:**

- Individual order lookup is not supported
- Only Accounts and Orders endpoints are available
- Order management (edit, cancel) endpoints are limited
- Returns standardized test data rather than real account information

**Testing in Sandbox:**

- Market and limit orders work as expected
- Validation and error handling can be tested
- Historical order listing provides test data
- Order fills endpoint returns sample trade data

### Building and Running

```bash
dotnet restore  # Install dependency packages 
dotnet build    # Compile the project
dotnet run      # Run the application
```

The API will be available at `http://localhost:55949` or whatever your local host port number is.

## API Endpoints

### Account Endpoints

- `GET /api/CoinbaseAccount/config` - View the current configuration (for debugging)
- `GET /api/CoinbaseAccount/accounts` - Get all Coinbase accounts
- `GET /api/CoinbaseAccount/account-details` - Get details for an account with a positive balance
- `GET /api/CoinbaseAccount/account/{accountId}` - Get details for a specific account

### Order Endpoints

- `POST /api/CoinbaseOrder/orders` - Create an order with optional position tracking
- `GET /api/CoinbaseOrder/historical/fills` - Get historical fill information for orders with optional filtering
- `GET /api/CoinbaseOrder/historical/batch` - Get historical order information with optional filtering

### OMS Settings Endpoints

- `GET /api/oms/settings` - Get the current global OMS tracking mode and active store
- `POST /api/oms/settings` - Update global OMS tracking mode (`none`, `trades_only`, `positions`)

## Order Processing

### Order Lifecycle

1. **Order Creation**: User submits order request
2. **Validation**: Comprehensive pre-trade validation
3. **API Submission**: Order sent to Coinbase Advanced Trade API
4. **Immediate Response**: Order response returned to user immediately
5. **Background Monitoring**: Asynchronous order status monitoring (5-second polling, 30-minute timeout)
6. **Position Management**: Optional position tracking, decided upon order placement

### Background Processing

- **Polling Interval**: 5 seconds
- **Default Timeout**: 30 minutes
- **GTD Orders**: Respects end_time for timeout calculation
- **Max Attempts**: 1000 polling attempts (safety limit)
- **Retry Logic**: 3 retries for API errors with exponential backoff

## Order Validation

The API performs comprehensive validation before submitting orders to Coinbase:

### Product Status Validation

- Checks if trading is disabled for the product
- Verifies product status (online/offline/delisted)
- Validates product-specific restrictions (limit-only, etc.)

### Order Size Validation

- Validates base size against product's base_increment
- Ensures order meets minimum funds requirement
- Checks quote size formatting and validity
- **For market BUY**: `quote_size` is required and `base_size` is rejected
- **For market SELL**: `base_size` is required and `quote_size` is rejected
- No automatic `base_size` to `quote_size` conversion is performed
- **For limit orders**: Either `base_size` OR `quote_size` is required (not both)
- Exactly one order configuration is allowed per request:
  - `market_market_ioc` OR `limit_limit_gtc` OR `limit_limit_gtd`

### Validation Response

The API performs validation before submitting orders and returns a ValidationResult containing:

```json
{
    "isValid": true,
    "warnings": [],
    "validationTimestamp": "2024-03-21T10:00:00Z",
    "productId": "BTC-USD",
    "status": "online",
    "tradingDisabled": false
}
```

Warnings are provided for:

- Trading disabled or offline products
- Delisted products
- Invalid base size increments
- Orders below minimum funds
- Limit-only product restrictions

### Position Tracking

The API supports optional position tracking for trade management:

- `tracking_mode`: Optional per-request override (`none`, `trades_only`, `positions`)
  - `**none**`: place order only, no background monitoring or DB tracking
  - `**trades_only**`: track only FILLED executions in `Trade_Executions`
  - `**positions**`: full position opening/closing workflow
- `position_type`: Optional field that can be "LONG", "SHORT", "OFFLOAD", or "BUY" (case-insensitive)
  - **"LONG"**: Used with BUY orders to open new long positions
  - **"SHORT"**: Used with SELL orders to open new short positions  
  - **"OFFLOAD"**: Used with SELL orders to close existing long positions, or with BUY orders to close existing short positions
  - **"BUY"**: Used with BUY orders for simple purchases not tied to trading strategy
  - **Omitted / null**: Skips position management entirely for simple trading
- When provided, used to track position direction and calculate P&L
- When omitted, the position / asset management system is bypassed
- Positions are automatically found and closed based on `position_type` and `side` combination using the earliest record_opened_at timestamp
- `position_id` field exists in the DTO but is not currently used in the API implementation

### Side & Position Type Combinations


| Side       | Position Type  | Action                    | Description                                     |
| ---------- | -------------- | ------------------------- | ----------------------------------------------- |
| BUY        | LONG           | Create new LONG position  | Opens a new long position for trading strategy  |
| BUY        | BUY            | Create new BUY position   | Simple purchase not tied to trading strategy    |
| BUY        | OFFLOAD        | Close SHORT positions     | Closes existing short positions (FIFO)          |
| SELL       | SHORT          | Create new SHORT position | Opens a new short position for trading strategy |
| SELL       | OFFLOAD        | Close LONG positions      | Closes existing long positions (FIFO)           |
| BUY / SELL | null / omitted | No position tracking      | Simple trading without position management      |


## Order Request Format

### Simple Trading (No Position Management)

To perform simple trades without position tracking, set `tracking_mode` to `none`:

```json
{
    "client_order_id": "optional-unique-id",
    "product_id": "BTC-USD",
    "side": "BUY",
    "tracking_mode": "none",
    "order_configuration": {
        "market_market_ioc": {
            "quote_size": "20000"
        }
    }
}
```

### Position-Managed Trading

For trades with position tracking and management:

```json
{
    "client_order_id": "optional-unique-id", // Auto-generated through the GenerateCoinbaseClientOrderId Utility
    "product_id": "BTC-USD",
    "side": "BUY",  // or "SELL"
    "tracking_mode": "positions", // Optional override: none | trades_only | positions
    "position_type": "LONG",  // "LONG", "SHORT", "OFFLOAD", or "BUY" - Optional for position tracking, is case insensitive
    "position_id": "optional-uuid", // Currently unused in the API implementation
    "order_configuration": {
        "market_market_ioc": {
            // For market BUY: quote_size is required
            "quote_size": "20000"   // Amount to spend in quote currency (e.g., USD)
        }
        // OR for limit orders (GTC - Good Till Canceled):
        "limit_limit_gtc": {
            "base_size": "0.001",    // Required: Amount in base currency (e.g., BTC) - OR "quote_size", not both
            "limit_price": "20000"   // Required: Price per unit
        }
        // OR for limit orders (GTD - Good Till Date):
        "limit_limit_gtd": {
            "quote_size": "20000",   // Required: Amount in quote currency (e.g., USD) - OR "base_size", not both
            "end_time": "2024-12-31T23:59:59Z"  // Required: UTC timestamp when the order expires
        }
    }
}
```

Market SELL example:

```json
{
    "client_order_id": "optional-unique-id",
    "product_id": "BTC-USD",
    "side": "SELL",
    "tracking_mode": "positions",
    "position_type": "OFFLOAD",
    "order_configuration": {
        "market_market_ioc": {
            "base_size": "0.001"
        }
    }
}
```

## Database Schema

### Position Management Tables

- `Position_Records` - Tracks overall position status and P&L
  - UUID-based position tracking (`position_uuid`)
  - Position types: "LONG", "SHORT", "OFFLOAD", "BUY" (max 10 chars)
  - Asset pairs (max 20 chars)
  - Decimal(18,8) precision for all monetary values, including `currency_spent`
  - Filtered indexes for efficient open position queries
  - Automatic timestamp generation (`record_opened_at`)
- `Opening_Trades` - Initial position establishment
  - Links to Position_Records via `position_uuid`
  - Side field supports: "BUY", "SELL", "LONG", "SHORT", "OFFLOAD", "BUY" (max 10 chars)
  - Tracks entry price, acquired quantity, `currency_spent`, and commission
  - Trade ID from Coinbase (max 255 chars)
- `Closing_Trades` - Position closure tracking
  - Links to both Position_Records and Opening_Trades
  - Side field always "BUY" or "SELL" (max 10 chars)
  - Supports partial position closure
  - Tracks offloaded quantity, offloaded price, `currency_spent`, and commission
- `Trade_Executions` - Filled execution journal for `trades_only` mode
  - Stores side, asset pair, acquired price/quantity, `currency_spent`, commission, and trade time
- `oms_runtime_state` - Persists global OMS tracking mode across restarts

### Product Information Table

- `ProductInfo` - Stores detailed configuration and trading parameters for each asset-pair available on Coinbase. 
  #### Which help us with:
  - Unique indexing on ProductId for fast lookups
  - Storing trading status and restrictions
  - Tracking base/quote increments and minimum funds
  - Including LastUpdated timestamp for cache management
  - Full decimal precision for currency-related fields
  - Maintaining product status and trading flags

Example asset-pair:

```json
{
    "id": "BTC-USD",
    "base_currency": "BTC",
    "quote_currency": "USD",
    "quote_increment": "0.01",
    "base_increment": "0.00000001",
    "display_name": "BTC-USD",
    "min_market_funds": "1",
    "margin_enabled": false,
    "post_only": false,
    "limit_only": false,
    "cancel_only": false,
    "status": "online",
    "status_message": "",
    "trading_disabled": false,
    "fx_stablecoin": false,
    "max_slippage_percentage": "0.02000000",
    "auction_mode": false,
    "high_bid_limit_percentage": ""
}
```

## Supported Order Types

- `limit_limit_gtd` - Good Till Date limit orders (GTD)
- `limit_limit_gtc` - Good Till Canceled limit orders (GTC)
- `market_market_ioc` - Immediate-or-Cancel market orders (IOC)

## Testing

Tests now run from a dedicated test project:

```bash
dotnet test "crypto-bot-api.Tests/crypto-bot-api.Tests.csproj" -c Release
```

Run a focused class:

```bash
dotnet test "crypto-bot-api.Tests/crypto-bot-api.Tests.csproj" --filter "FullyQualifiedName~OrderValidationServiceTests"
```

## Error Handling & Reliability

### Error Handling Strategy

- **Validation Errors**: Return detailed validation results instead of failing
- **API Errors**: Automatic retry with exponential backoff (3 attempts)
- **Timeout Handling**: Configurable timeouts with proper cancellation
- **Database Transactions**: ACID compliance for position management
- **Graceful Degradation**: Continues operation even if some services fail

### Rate Limiting

- **Automatic Rate Limiting**: Built-in rate limiting for Coinbase API calls
- **Exponential Backoff**: Intelligent retry logic for failed requests
- **Request Queuing**: Proper request queuing to respect API limits

## Technologies Used

- C#
- .NET 9.0
- Testing Framework:
  - Dedicated test project: `crypto-bot-api.Tests`
  - Moq (4.20.72) for mocking
  - Microsoft.NET.Test.Sdk (17.12.0)
  - MSTest.TestAdapter/Framework (3.6.4)
- Database:
  - PostgreSQL with Npgsql.EntityFrameworkCore.PostgreSQL (9.0.4)
  - Entity Framework Core (9.0.4) for:
    - Design (migrations)
    - InMemory (unit testing)
    - Sqlite (integration testing)
- API & Authentication:
  - Coinbase Advanced Trade API
  - Microsoft.IdentityModel.Tokens (8.9.0)
  - System.IdentityModel.Tokens.Jwt (8.9.0)
  - BouncyCastle.NetCore (2.2.1) for Ed25519 JWT signing
  - NSec.Cryptography (25.4.0) for cryptographic operations
- Documentation:
  - Swashbuckle.AspNetCore (9.0.3)
  - Microsoft.AspNetCore.OpenApi (9.0.4)

