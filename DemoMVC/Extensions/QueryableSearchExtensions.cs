using System.Linq.Expressions;

namespace DemoMVC.Extensions;

public static class QueryableSearchExtensions
{
    private static readonly System.Reflection.MethodInfo ContainsMethod =
        typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

    public static IQueryable<T> SearchBy<T>(
        this IQueryable<T> query,
        string? searchTerm,
        params Expression<Func<T, string?>>[] properties)
    {
        ArgumentNullException.ThrowIfNull(query);

        var keyword = Normalize(searchTerm);
        if (keyword.Length == 0)
        {
            return query;
        }

        if (properties.Length == 0)
        {
            throw new ArgumentException(
                "At least one searchable string property must be specified.",
                nameof(properties));
        }

        var parameter = Expression.Parameter(typeof(T), "item");
        Expression? predicate = null;

        foreach (var propertySelector in properties)
        {
            var property = new ParameterReplacer(
                propertySelector.Parameters[0],
                parameter).Visit(propertySelector.Body)!;

            var notNull = Expression.NotEqual(
                property,
                Expression.Constant(null, typeof(string)));
            var contains = Expression.Call(
                property,
                ContainsMethod,
                Expression.Constant(keyword));
            var propertyPredicate = Expression.AndAlso(notNull, contains);

            predicate = predicate == null
                ? propertyPredicate
                : Expression.OrElse(predicate, propertyPredicate);
        }

        return query.Where(
            Expression.Lambda<Func<T, bool>>(predicate!, parameter));
    }

    private static string Normalize(string? searchTerm) =>
        string.Join(
            " ",
            (searchTerm ?? string.Empty).Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries));

    private sealed class ParameterReplacer(
        ParameterExpression source,
        ParameterExpression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == source ? replacement : base.VisitParameter(node);
    }
}
