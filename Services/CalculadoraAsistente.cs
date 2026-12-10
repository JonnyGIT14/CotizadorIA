using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CotizadorIA.Services;

public static class CalculadoraAsistente
{
    public static bool IntentarCalcular(string? expresion, string mensaje, out decimal resultado)
    {
        resultado = 0;
        if (string.IsNullOrWhiteSpace(expresion) || expresion.Length > 120)
        {
            return false;
        }

        var formula = Normalizar(expresion);
        var solicitud = Normalizar(Regex.Replace(mensaje,
            @"\b(?:dividido\s+(?:entre|por)|entre)\b", "/", RegexOptions.IgnoreCase));
        var inicio = solicitud.IndexOf(formula, StringComparison.Ordinal);
        if (formula.Length == 0 || inicio < 0
            || inicio > 0 && EsParteDeOperacion(solicitud[inicio - 1])
            || inicio + formula.Length < solicitud.Length && EsParteDeOperacion(solicitud[inicio + formula.Length]))
        {
            return false;
        }

        try
        {
            var parser = new Parser(formula);
            resultado = parser.Leer();
            return true;
        }
        catch (Exception ex) when (ex is FormatException or DivideByZeroException or OverflowException)
        {
            return false;
        }
    }

    private static bool EsParteDeOperacion(char valor) => char.IsAsciiDigit(valor) || valor is '.' or '+' or '-' or '*' or '/' or '(' or ')';

    private static string Normalizar(string texto)
    {
        var resultado = new StringBuilder(texto.Length);
        foreach (var caracter in texto)
        {
            if (!char.IsWhiteSpace(caracter))
            {
                resultado.Append(caracter switch { '×' => '*', '÷' => '/', _ => caracter });
            }
        }
        return resultado.ToString();
    }

    private sealed class Parser(string texto)
    {
        private int _indice;

        public decimal Leer()
        {
            var valor = Sumar();
            if (_indice != texto.Length)
            {
                throw new FormatException();
            }
            return valor;
        }

        private decimal Sumar()
        {
            var valor = Multiplicar();
            while (_indice < texto.Length && texto[_indice] is '+' or '-')
            {
                var operador = texto[_indice++];
                var derecho = Multiplicar();
                valor = operador == '+' ? valor + derecho : valor - derecho;
            }
            return valor;
        }

        private decimal Multiplicar()
        {
            var valor = Factor();
            while (_indice < texto.Length && texto[_indice] is '*' or '/')
            {
                var operador = texto[_indice++];
                var derecho = Factor();
                valor = operador == '*' ? valor * derecho : valor / derecho;
            }
            return valor;
        }

        private decimal Factor()
        {
            if (_indice < texto.Length && texto[_indice] == '(')
            {
                _indice++;
                var valor = Sumar();
                if (_indice >= texto.Length || texto[_indice++] != ')')
                {
                    throw new FormatException();
                }
                return valor;
            }

            var inicio = _indice;
            if (_indice < texto.Length && texto[_indice] == '-')
            {
                _indice++;
            }
            while (_indice < texto.Length && (char.IsAsciiDigit(texto[_indice]) || texto[_indice] == '.'))
            {
                _indice++;
            }
            if (!decimal.TryParse(texto.AsSpan(inicio, _indice - inicio),
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var numero))
            {
                throw new FormatException();
            }
            return numero;
        }
    }
}
