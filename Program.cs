using System.Globalization;
using System.Text;

interface IHasAmount
{
    decimal Amount { get; }
}

class Expense : IHasAmount
{
    public string Category { get; }
    public string Shop { get; }
    public decimal Amount { get; }
    public DateTime Date { get; }

    public Expense(string category, string shop, decimal amount, DateTime date)
    {
        Category = category;
        Shop = shop;
        Amount = amount;
        Date = date;
    }
}

class BudgetExceededEventArgs<T> : EventArgs
{
    public T Item { get; }
    public decimal Total { get; }
    public decimal Budget { get; }

    public BudgetExceededEventArgs(T item, decimal total, decimal budget)
    {
        Item = item;
        Total = total;
        Budget = budget;
    }
}

class ExpenseLog<T> where T : IHasAmount
{
    private readonly List<T> _items = new();
    private readonly decimal _budget;
    private Func<T, string>? _grouping; // null: групування не задано

    public event EventHandler<BudgetExceededEventArgs<T>>? BudgetExceeded;

    public ExpenseLog(decimal budget) => _budget = budget;

    public void Add(T item)
    {
        _items.Add(item);
        decimal total = GetTotal();

        if (total > _budget)
        {
            OnBudgetExceeded(new BudgetExceededEventArgs<T>(item, total, _budget));
        }
    }

    public decimal GetTotal()
    {
        decimal total = 0;
        ForEach(item => total += item.Amount);
        return total;
    }

    public Dictionary<string, decimal> GetReport()
    {
        var report = new Dictionary<string, decimal>();

        foreach (T item in _items)
        {
            string group = _grouping?.Invoke(item) ?? "Усього";
            report[group] = report.GetValueOrDefault(group) + item.Amount;
        }

        return report;
    }

    public void ForEach(Action<T> action)
    {
        foreach (T item in _items)
        {
            action(item);
        }
    }

    public void SetGrouping(Func<T, string>? grouping) => _grouping = grouping;

    protected virtual void OnBudgetExceeded(BudgetExceededEventArgs<T> e) =>
        BudgetExceeded?.Invoke(this, e);
}

class Program
{
    const decimal Budget = 2000m;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (OperatingSystem.IsWindows())
        {
            Console.InputEncoding = Encoding.Unicode;
        }

        var log = new ExpenseLog<Expense>(Budget);
        var overBudget = new List<Expense>();

        log.BudgetExceeded += PrintWarning;                        // іменований метод
        log.BudgetExceeded += (sender, e) => overBudget.Add(e.Item); // лямбда-вираз

        log.Add(new Expense("Їжа", "АТБ", 500m, new DateTime(2026, 11, 20)));
        log.Add(new Expense("Їжа", "Сільпо", 400m, new DateTime(2026, 12, 3)));
        log.Add(new Expense("Транспорт", "WOG", 600m, new DateTime(2026, 12, 7)));

        bool isRunning = true;

        while (isRunning)
        {
            Console.WriteLine($"\n=== Облік витрат (бюджет: {Budget:0.##} грн) ===");
            Console.WriteLine("0. Вихід");
            Console.WriteLine("1. Додати витрату");
            Console.WriteLine("2. Показати всі витрати");
            Console.WriteLine("3. Показати звіт");
            Console.WriteLine("4. Обрати групування");
            Console.WriteLine("5. Показати покупки понад бюджет");

            int choice = ReadInt("Ваш вибір: ", 0, 5);

            isRunning = choice switch
            {
                1 => HandleAdd(log),
                2 => HandleShowAll(log),
                3 => HandleReport(log),
                4 => HandleGrouping(log),
                5 => HandleOverBudget(overBudget),
                0 => false,
                _ => true
            };
        }

        Console.WriteLine("Роботу завершено.");
    }

    static void PrintWarning(object? sender, BudgetExceededEventArgs<Expense> e)
    {
        Console.WriteLine($"Увага! Витрачено {e.Total:0.##} грн із бюджету {e.Budget:0.##} грн");
    }

    static bool HandleAdd(ExpenseLog<Expense> log)
    {
        string category = ReadNonEmpty("Категорія: ");
        string shop = ReadNonEmpty("Магазин: ");
        decimal amount = ReadAmount("Сума, грн: ");

        log.Add(new Expense(category, shop, amount, DateTime.Today));
        Console.WriteLine("Витрату додано.");
        return true;
    }

    static bool HandleShowAll(ExpenseLog<Expense> log)
    {
        Console.WriteLine();
        log.ForEach(PrintExpense);
        Console.WriteLine($"Загальна сума: {log.GetTotal():0.##} грн");
        return true;
    }

    static bool HandleReport(ExpenseLog<Expense> log)
    {
        Console.WriteLine("\nЗвіт:");

        foreach (var (group, sum) in log.GetReport())
        {
            Console.WriteLine($"{group}: {sum:0.##} грн");
        }

        return true;
    }

    static bool HandleGrouping(ExpenseLog<Expense> log)
    {
        Console.WriteLine("0 - без групування, 1 - за категорією, 2 - за магазином, 3 - за місяцем");

        Func<Expense, string>? grouping = ReadInt("Групування: ", 0, 3) switch
        {
            1 => e => e.Category,
            2 => e => e.Shop,
            3 => e => e.Date.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            _ => null
        };

        log.SetGrouping(grouping);
        Console.WriteLine("Групування змінено.");
        return true;
    }

    static bool HandleOverBudget(List<Expense> overBudget)
    {
        if (overBudget.Count == 0)
        {
            Console.WriteLine("Покупок понад бюджет немає.");
            return true;
        }

        Console.WriteLine("\nПокупки понад бюджет:");
        overBudget.ForEach(PrintExpense);
        return true;
    }

    static void PrintExpense(Expense e)
    {
        Console.WriteLine($"{e.Date:dd.MM.yyyy} | {e.Category} | {e.Shop} | {e.Amount:0.##} грн");
    }

    static string ReadNonEmpty(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            Console.WriteLine("Значення не може бути порожнім.");
        }
    }

    static decimal ReadAmount(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string input = (Console.ReadLine() ?? "").Replace(',', '.');

            if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
                && value > 0 && value <= 1_000_000_000m)
            {
                return value;
            }

            Console.WriteLine("Некоректне значення. Введіть додатне число (не більше мільярда).");
        }
    }

    static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);

            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine($"Некоректне значення. Введіть ціле число від {min} до {max}.");
        }
    }
}
