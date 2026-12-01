using System.Text.Json;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Sync;
using Gym.Station;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Gym.Tests.Station;

/// <summary>The canonical row format of the sync and the owner's "same design" rule at the model level.</summary>
public sealed class RowCodecAndSchemaTests
{
    [Fact]
    public void Values_have_one_canonical_form_whatever_the_database()
    {
        Assert.Equal("12.5", Json(12.50m));
        Assert.Equal("0", Json(0.00m));
        Assert.Equal("\"2026-12-01T09:30:15.1234560\"", Json(new DateTime(2026, 12, 1, 9, 30, 15, DateTimeKind.Utc).AddTicks(1_234_560)));
        Assert.Equal("\"2026-12-01T09:30:15.0000000\"", Json(DateTime.SpecifyKind(new DateTime(2026, 12, 1, 9, 30, 15), DateTimeKind.Unspecified)));
        Assert.Equal("\"2026-02-28\"", Json(new DateOnly(2026, 2, 28)));
        Assert.Equal("\"Syp\"", Json(Currency.Syp));
        Assert.Equal("\"0f8fad5b-d9cb-469f-a165-70867728950e\"", Json(Guid.Parse("0F8FAD5B-D9CB-469F-A165-70867728950E")));
        Assert.Equal("null", Json(null));
    }

    [Theory]
    [InlineData(typeof(decimal), "12.5")]
    [InlineData(typeof(decimal?), "null")]
    [InlineData(typeof(int), "42")]
    [InlineData(typeof(long?), "9000000000")]
    [InlineData(typeof(bool), "true")]
    [InlineData(typeof(string), "\"عربي\"")]
    [InlineData(typeof(DateOnly?), "\"2026-12-01\"")]
    [InlineData(typeof(DateTime), "\"2026-12-01T09:30:15.1234567\"")]
    [InlineData(typeof(MemberType), "\"PrivateTrainer\"")]
    [InlineData(typeof(Guid), "\"0f8fad5b-d9cb-469f-a165-70867728950e\"")]
    public void A_value_reads_back_as_written(Type type, string json)
    {
        using var document = JsonDocument.Parse(json);
        var value = RowCodec.Read(document.RootElement, type);
        using var again = JsonDocument.Parse(Json(value));
        Assert.Equal(value, RowCodec.Read(again.RootElement, type));
        Assert.Equal(document.RootElement.ToString(), again.RootElement.ToString());
        if (value is DateTime time)
        {
            Assert.Equal(DateTimeKind.Utc, time.Kind);
        }
    }

    [Fact]
    public void A_missing_column_reads_as_its_default()
    {
        Assert.Equal(0, RowCodec.Read(default, typeof(int)));
        Assert.Null(RowCodec.Read(default, typeof(string)));
        Assert.Null(RowCodec.Read(default, typeof(Guid?)));
    }

    [Theory]
    [InlineData(ModelScope.Reception)]
    [InlineData(ModelScope.Cafeteria)]
    public void A_station_model_has_the_server_columns_of_every_table_it_keeps(ModelScope scope)
    {
        using var server = ServerContext();
        using var station = StationContext(scope);
        foreach (var table in SyncTables.For(scope))
        {
            var expected = Describe(server, table);
            var actual = Describe(station, table);
            Assert.Equal(expected, actual);
            Assert.Contains(expected, c => c.StartsWith("row_version ", StringComparison.Ordinal));
        }

        var kept = station.Model.GetEntityTypes().Select(t => t.GetTableName()).OrderBy(t => t).ToList();
        Assert.Equal(SyncTables.For(scope).Select(t => t.Name).OrderBy(t => t), kept);
    }

    [Fact]
    public void A_cafeteria_station_model_has_no_member_data()
    {
        using var station = StationContext(ModelScope.Cafeteria);
        foreach (var type in new[] { typeof(Member), typeof(Subscription), typeof(CheckIn), typeof(Plan), typeof(StaffRating) })
        {
            Assert.Null(station.Model.FindEntityType(type));
        }
    }

    [Fact]
    public void Rows_made_on_a_station_get_provisional_negative_keys_and_numbers()
    {
        using var station = StationContext(ModelScope.Cafeteria);
        station.Provisional = new ProvisionalValues(-41);
        var sale = new Sale { Station = "Cafeteria 1", CashierId = 1, At = DateTime.UtcNow };
        station.Sales.Add(sale);
        Assert.True(sale.Id < -41, $"sale id {sale.Id}");
        Assert.True(sale.Number < 0 && sale.Number != sale.Id, $"receipt {sale.Number}");
        Assert.Null(station.Model.FindSequence(GymDbContext.SaleNumberSequence));
        using var server = ServerContext();
        Assert.NotNull(server.Model.FindSequence(GymDbContext.SyncVersionSequence));
    }

    [Fact]
    public void Receipt_numbers_are_the_station_code_and_a_counter()
    {
        Assert.Equal("7KQ2-00042", StationStore.FormatReceiptNumber("7KQ2", 42));
        Assert.Equal("7KQ2-123456", StationStore.FormatReceiptNumber("7KQ2", 123456));
    }

    internal static GymDbContext ServerContext()
    {
        var builder = new DbContextOptionsBuilder<GymDbContext>();
        GymDbContextOptions.Configure(builder, "Host=localhost;Database=titanfit_model;Username=model");
        return new GymDbContext(builder.Options);
    }

    internal static GymDbContext StationContext(ModelScope scope)
    {
        var builder = new DbContextOptionsBuilder<GymDbContext>();
        builder.UseSqlite("Data Source=:memory:").UseSnakeCaseNamingConvention()
            .ReplaceService<IModelCacheKeyFactory, GymModelCacheKeyFactory>();
        return new GymDbContext(builder.Options, scope);
    }

    private static List<string> Describe(GymDbContext db, SyncTable table) =>
        SyncTables.Columns(table.EntityType(db))
            .Select(c => $"{c.Name} {c.Property.ClrType.Name} null={c.Property.IsNullable} max={c.Property.GetMaxLength()}")
            .ToList();

    private static string Json(object? value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            RowCodec.Write(writer, value);
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
