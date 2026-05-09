# Skill: Crear Value Object de Dominio

Crea un nuevo Value Object inmutable en la capa de Dominio del proyecto.

## Value Object a crear: $ARGUMENTS

### ¿Cuándo usar un Value Object?

Un campo debe ser Value Object cuando:
- Tiene reglas de validación de formato (código postal, matrícula, número de expediente...)
- Su igualdad se basa en el valor, no en la identidad (`ES1234...AB` == `ES1234...AB`)
- Debe ser inmutable (no se modifica, se reemplaza)

### Plantilla base

`backend/src/Domain/ValueObjects/<NombreVO>.cs`:

```csharp
namespace ElectricityCommercializer.Domain.ValueObjects;

/// <summary>
/// Value Object que representa <descripción en español>.
/// Reglas: <reglas de validación>.
/// </summary>
public sealed class <NombreVO> : IEquatable<<NombreVO>>
{
    /// <summary>Valor interno del <NombreVO>.</summary>
    public string Value { get; }

    /// <summary>Constructor privado. Usar <see cref="Create"/> para instanciar.</summary>
    private <NombreVO>(string value) => Value = value;

    /// <summary>
    /// Crea una instancia de <NombreVO> validando <qué valida>.
    /// </summary>
    /// <param name="value">Valor a validar.</param>
    /// <returns>Instancia válida de <NombreVO>.</returns>
    /// <exception cref="ArgumentException">Si el formato no es válido.</exception>
    public static <NombreVO> Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("El <nombre> no puede estar vacío.", nameof(value));

        var normalized = value.Trim().ToUpperInvariant(); // ajustar normalización

        // ─── Validaciones específicas ────────────────────────────────────
        if (normalized.Length != <LongitudEsperada>)
            throw new ArgumentException($"El <nombre> debe tener <N> caracteres.", nameof(value));

        // Añadir más validaciones de formato aquí...

        return new <NombreVO>(normalized);
    }

    // ─── Igualdad estructural ─────────────────────────────────────────────
    public bool Equals(<NombreVO>? other) => other is not null && Value == other.Value;
    public override bool Equals(object? obj) => obj is <NombreVO> vo && Equals(vo);
    public override int GetHashCode() => Value.GetHashCode();
    public override string ToString() => Value;

    public static bool operator ==(<NombreVO> left, <NombreVO> right) => left.Equals(right);
    public static bool operator !=(<NombreVO> left, <NombreVO> right) => !left.Equals(right);
}
```

### Integración en la Entidad

En `Domain/Entities/Contract.cs` (o la entidad que corresponda):
```csharp
/// <summary>Descripción del campo.</summary>
public <NombreVO> <NombreCampo> { get; private set; } = null!;
```

En el método `Create()` y `Update()`:
```csharp
<NombreCampo> = <NombreVO>.Create(<parametro>),
```

### Configuración EF Core

En `Infrastructure/Data/Configurations/ContractConfiguration.cs`:
```csharp
builder.Property(c => c.<NombreCampo>)
    .HasColumnName("<nombre_columna>")
    .HasMaxLength(<longitud>)
    .IsRequired()
    .HasConversion(
        vo => vo.Value,
        value => <NombreVO>.Create(value));
```

### Tests unitarios

`backend/tests/Domain.Tests/ValueObjects/<NombreVO>Tests.cs`:

```csharp
public class <NombreVO>Tests
{
    [Theory]
    [InlineData("<valor_valido_1>")]
    [InlineData("<valor_valido_2>")]
    public void Create_WithValidValue_ReturnsInstance(string valid)
    {
        var vo = <NombreVO>.Create(valid);
        Assert.NotNull(vo);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("<valor_invalido>")]
    public void Create_WithInvalidValue_ThrowsArgumentException(string? invalid)
    {
        Assert.Throws<ArgumentException>(() => <NombreVO>.Create(invalid!));
    }

    [Fact]
    public void Equality_SameValue_AreEqual()
    {
        var vo1 = <NombreVO>.Create("<valor>");
        var vo2 = <NombreVO>.Create("<valor>");
        Assert.Equal(vo1, vo2);
        Assert.True(vo1 == vo2);
    }

    [Fact]
    public void Equality_DifferentValues_AreNotEqual()
    {
        var vo1 = <NombreVO>.Create("<valor1>");
        var vo2 = <NombreVO>.Create("<valor2>");
        Assert.NotEqual(vo1, vo2);
    }
}
```

---

## Checklist

- [ ] `sealed class` que implementa `IEquatable<T>`
- [ ] Constructor `private` — solo se instancia vía `Create()`
- [ ] Normalización del valor (trim, uppercase si aplica)
- [ ] Validaciones exhaustivas con mensajes claros en español
- [ ] `Equals`, `GetHashCode`, `ToString`, operadores `==` y `!=`
- [ ] Integrado en la entidad (propiedad + parámetro en Create/Update)
- [ ] Conversor EF Core en la configuración (`.HasConversion(...)`)
- [ ] Mapeo en `AutoMapperProfile.cs` (`.ForMember(... opt.MapFrom(src => src.VO.Value))`)
- [ ] Tests: casos válidos, casos inválidos y igualdad estructural
