using System.Globalization;
using System.Reflection;

namespace Transport.Tests
{
    /// <summary>
    /// The fields of any form, so a save that loses one is seen, also a field newer than the test.
    /// Ids are the test's to fill in, with rows for them to point at.
    /// </summary>
    public static class FormFields
    {
        /// <summary>Gives every field another value than it has.</summary>
        public static void ChangeAll(object form)
        {
            int number = 0;
            foreach (PropertyInfo field in FieldsOf(form))
            {
                if (field.Name.EndsWith("Id", StringComparison.Ordinal))
                    continue;

                number++;
                field.SetValue(form, Another(TypeOf(field), field.GetValue(form), number));
            }
        }

        /// <summary>Each field as "name: value", less the form's own id and those named.</summary>
        public static List<string> Of(object form, params string[] except)
        {
            return FieldsOf(form)
                .Where(x => x.Name != "Id" && !except.Contains(x.Name))
                .Select(x => string.Create(CultureInfo.InvariantCulture, $"{x.Name}: {x.GetValue(form)}"))
                .ToList();
        }

        // Lists, pictures and the rows behind an id are not fields of the form.
        private static List<PropertyInfo> FieldsOf(object form)
        {
            Type[] simple = [typeof(string), typeof(int), typeof(float), typeof(bool)];

            return form.GetType()
                .GetProperties()
                .Where(x => x.CanWrite && (TypeOf(x).IsEnum || simple.Contains(TypeOf(x))))
                .ToList();
        }

        private static Type TypeOf(PropertyInfo field)
        {
            return Nullable.GetUnderlyingType(field.PropertyType) ?? field.PropertyType;
        }

        private static object Another(Type type, object? value, int number)
        {
            if (type.IsEnum)
            {
                Array values = Enum.GetValues(type);
                int next = 0;
                if (value != null)
                    next = (Array.IndexOf(values, value) + 1) % values.Length;

                return values.GetValue(next)!;
            }

            if (type == typeof(string))
                return $"{value}text {number}";
            if (type == typeof(bool))
                return !(bool)(value ?? false);
            if (type == typeof(int))
                return (int)(value ?? 0) + number;

            return (float)(value ?? 0f) + (number / 100f);
        }
    }
}
