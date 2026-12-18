using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace BenchBoot.App;

/// <summary>Visível quando o valor é verdadeiro, não nulo, não vazio ou maior que zero. "Inverter" troca.</summary>
public sealed class Visivel : IValueConverter
{
    public bool Inverter { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var mostra = value switch
        {
            null => false,
            bool b => b,
            string s => s.Length > 0,
            int i => i > 0,
            _ => true,
        };
        return mostra != Inverter ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Compara um enum (ou número) com o parâmetro: para estilos por estado.</summary>
public sealed class Igual : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Fração de 0 a 1 vezes a largura disponível: para as barras de progresso desenhadas.</summary>
public sealed class Largura : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [double fracao, double largura] && !double.IsNaN(largura)
            ? Math.Clamp(fracao, 0, 1) * largura
            : 0d;

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Estado de um passo do assistente: "feito", "atual" ou "futuro", comparando o passo atual com o parâmetro.</summary>
public sealed class EstadoDoPasso : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var atual = value is int a ? a : 0;
        var este = int.Parse(parameter?.ToString() ?? "0", CultureInfo.InvariantCulture);
        return atual > este ? "feito" : atual == este ? "atual" : "futuro";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Texto em maiúsculas (rótulos dos cartões).</summary>
public sealed class Maiusculas : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value?.ToString() ?? string.Empty).ToUpper(culture);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
