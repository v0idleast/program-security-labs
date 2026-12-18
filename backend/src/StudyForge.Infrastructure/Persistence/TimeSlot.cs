using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;

namespace StudyForge.Infrastructure.Persistence;

/// <summary>
/// Lets SQL group a timestamp column by 15-minute slots. Works on UTC columns stored with
/// <c>DateTimeOffsetToBinaryConverter</c>, whose integer is <c>(ticks / 1000) × 2048</c>.
/// </summary>
internal static class TimeSlot
{
    public static readonly TimeSpan Length = TimeSpan.FromMinutes(15);

    /// <summary>Number of the slot containing <paramref name="column"/>. Only for use inside EF queries.</summary>
    public static long Of(DateTimeOffset column) => throw new InvalidOperationException("TimeSlot.Of works only in database queries.");

    public static DateTimeOffset StartOf(long slot) => new(slot * Length.Ticks, TimeSpan.Zero);

    public static void Register(ModelBuilder modelBuilder) =>
        modelBuilder.HasDbFunction(() => Of(default)).HasTranslation(args => new SqlBinaryExpression(
            ExpressionType.Divide,
            new SqlUnaryExpression(ExpressionType.Convert, args[0], typeof(long), LongTypeMapping.Default),
            new SqlConstantExpression(Length.Ticks / 1000 * 2048, LongTypeMapping.Default),
            typeof(long),
            LongTypeMapping.Default));
}
