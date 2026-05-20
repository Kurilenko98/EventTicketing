using System.Reflection;

namespace EventTicketing.Application.UnitTests.Helpers;

public static class TestEntityFactory
{
    /// <summary>
    /// Creates an entity using its public constructor, then overrides the Id
    /// property via the non-public setter.
    /// </summary>
    public static TEntity CreateWithId<TEntity>(Guid id, params object[] constructorArgs) where TEntity : class
    {
        var rawInstance = Activator.CreateInstance(typeof(TEntity), constructorArgs)
    ?? throw new InvalidOperationException($"Failed to create an instance of {typeof(TEntity).FullName}.");

        var entity = (TEntity)rawInstance;

        SetPrivateId(entity, id);
        return entity;
    }

    private static void SetPrivateId<TEntity>(TEntity entity, Guid id) where TEntity : class
    {
        var idProperty = typeof(TEntity).GetProperty("Id")
            ?? throw new InvalidOperationException($"Property 'Id' not found on {typeof(TEntity).Name}");

        if (idProperty.CanWrite)
        {
            // public/private setter доступен через рефлексию
            idProperty.SetValue(entity, id);
        }
        else
        {
            // fallback для init-only свойства
            var setMethod = idProperty.GetSetMethod(nonPublic: true)
                ?? throw new InvalidOperationException("Cannot find non-public setter for 'Id'");
            setMethod.Invoke(entity, new object[] { id });
        }
    }
}