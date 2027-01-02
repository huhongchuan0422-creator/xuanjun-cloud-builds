using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Workspace
{
    internal sealed class UnifiedTokenQuote
    {
        public readonly string Id, Provider, Model;
        public readonly long RateFen, AvailableTokens;

        public UnifiedTokenQuote(string id, string provider, string model, long rateFen, long availableTokens)
        {
            if (String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(provider) ||
                String.IsNullOrWhiteSpace(model) || rateFen <= 0 || availableTokens < 0)
                throw new ArgumentException("Invalid Token quote");
            Id = id;
            Provider = provider;
            Model = model;
            RateFen = rateFen;
            AvailableTokens = availableTokens;
        }
    }

    internal FrameworkElement CreateUnifiedTokenSelection(
        string listingId, string supplier, IReadOnlyList<UnifiedTokenQuote> quotes,
        Func<string, Task<IReadOnlyList<UnifiedTokenQuote>>> readCurrentQuotes,
        Func<string, UnifiedTokenQuote[], long?, long?, Task> connect)
    {
        if (String.IsNullOrWhiteSpace(listingId) || String.IsNullOrWhiteSpace(supplier) ||
            quotes == null || readCurrentQuotes == null || connect == null)
            throw new ArgumentException("Missing Token supply");
        var supply = quotes.ToArray();
        if (supply.Any(quote => quote == null) || supply.Select(quote => quote.Id).Distinct(StringComparer.Ordinal).Count() != supply.Length)
            throw new ArgumentException("Invalid Token supply models");

        var content = new StackPanel();
        content.Children.Add(Text("选择对话模型", 20, true));
        content.Children.Add(Text(supplier));
        var choices = new List<CheckBox>();
        var modes = new WrapPanel();
        var quantity = new RadioButton { Content = "按用量", IsChecked = true, Margin = new Thickness(0, 6, 12, 6) };
        var budget = new RadioButton { Content = "按预算", Margin = new Thickness(0, 6, 0, 6) };
        modes.Children.Add(quantity);
        modes.Children.Add(budget);
        var input = new TextBox { MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 200, Padding = new Thickness(8) };
        var caption = Text("");
        AutomationProperties.SetLabeledBy(input, caption);
        var estimate = Text("");
        var error = Text("");
        const decimal million = 1000000m;
        var culture = CultureInfo.InvariantCulture;
        Func<decimal, string> yuan = fen => "¥" + (fen / 100m).ToString("0.00", culture);
        Func<UnifiedTokenQuote[], decimal> available = models => models.Sum(quote => (decimal)quote.AvailableTokens);
        Func<decimal, string> millions = tokens => (tokens / million).ToString("0.######", culture);
        Func<UnifiedTokenQuote[]> selected = () => supply.Where((quote, index) => choices[index].IsChecked == true).ToArray();
        Func<long?> amount = () =>
        {
            decimal value;
            string text = input.Text.Trim();
            int point = text.IndexOf('.');
            if ((point >= 0 && text.Length - point - 1 > (quantity.IsChecked == true ? 6 : 2)) ||
                !Decimal.TryParse(text, NumberStyles.AllowDecimalPoint, culture, out value))
                return null;
            decimal factor = quantity.IsChecked == true ? million : 100m;
            if (value <= 0 || value > long.MaxValue / factor) return null;
            decimal scaled = value * factor;
            return scaled == Decimal.Truncate(scaled) ? (long?)scaled : null;
        };
        Button submit = null;
        bool busy = false;
        Action update = () =>
        {
            var models = selected();
            long? value = amount();
            bool exceedsStock = quantity.IsChecked == true && value.HasValue && value.Value > available(models);
            submit.IsEnabled = !busy && models.Length > 0 && value.HasValue && !exceedsStock;
            estimate.Text = "";
            if (!value.HasValue || models.Length == 0) return;
            if (exceedsStock)
            {
                estimate.Text = "所选模型最多可用 " + millions(available(models)) + " 百万 Token";
                return;
            }
            if (quantity.IsChecked != true)
            {
                if (models.All(quote => quote.RateFen > value.Value * million))
                {
                    submit.IsEnabled = false;
                    estimate.Text = "当前预算不足以使用所选模型。";
                    return;
                }
                estimate.Text = models.Length == 1
                    ? "最多可用 " + millions(Math.Min(available(models), Decimal.Floor(value.Value * million / models[0].RateFen))) + " 百万 Token"
                    : "共用预算 " + yuan(value.Value) + "，按实际用量结算";
                return;
            }
            // A price bound cannot allocate more tokens to any model than its quoted stock.
            Func<IEnumerable<UnifiedTokenQuote>,decimal> estimateFen = ordered =>
            {
                decimal remaining = value.Value, cost = 0m;
                foreach (var quote in ordered)
                {
                    var taken = Math.Min(remaining, quote.AvailableTokens);
                    cost += taken / million * quote.RateFen;
                    remaining -= taken;
                    if (remaining == 0) break;
                }
                return Decimal.Ceiling(cost);
            };
            decimal low = estimateFen(models.OrderBy(quote => quote.RateFen));
            decimal high = estimateFen(models.OrderByDescending(quote => quote.RateFen));
            estimate.Text = low == high ? "预计 " + yuan(low) : "预计 " + yuan(low) + " 至 " + yuan(high);
        };
        submit = Primary("接入", async () =>
        {
            long? value = amount();
            var models = selected();
            bool byQuantity = quantity.IsChecked == true;
            if (busy || !submit.IsEnabled || !value.HasValue || models.Length == 0) return;
            busy = true;
            content.IsEnabled = false;
            error.Text = "";
            update();
            try
            {
                var latestQuotes = await readCurrentQuotes(listingId);
                if (latestQuotes == null || byQuantity != (quantity.IsChecked == true) || value != amount() ||
                    !models.SequenceEqual(selected())) return;
                var current = latestQuotes.ToDictionary(quote => quote.Id, StringComparer.Ordinal);
                var refreshed = new UnifiedTokenQuote[models.Length];
                for (int index = 0; index < models.Length; index++)
                {
                    var selectedQuote = models[index];
                    UnifiedTokenQuote latest;
                    if (!current.TryGetValue(selectedQuote.Id, out latest) || latest.Provider != selectedQuote.Provider ||
                        latest.Model != selectedQuote.Model || latest.RateFen != selectedQuote.RateFen ||
                        latest.AvailableTokens == 0)
                    {
                        error.Text = "所选模型的报价或余量已变化，请重新选择。";
                        return;
                    }
                    refreshed[index] = latest;
                }
                if (byQuantity && value.Value > available(refreshed))
                {
                    error.Text = "当前余量不足，请重新选择。";
                    return;
                }
                await connect(listingId, refreshed, byQuantity ? value : null, byQuantity ? null : value);
            }
            catch { error.Text = "接入未完成，请重试。"; }
            finally { busy = false; content.IsEnabled = true; update(); }
        });
        foreach (var quote in supply)
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var box = new CheckBox { IsEnabled = quote.AvailableTokens > 0, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(box, "选择 " + quote.Provider + " · " + quote.Model);
            choices.Add(box);
            box.Checked += (s, e) => update();
            box.Unchecked += (s, e) => update();
            Add(line, box, Dock.Right);
            var remaining = Text("余 " + (quote.AvailableTokens / million).ToString("0.######", culture) + " 百万");
            remaining.Margin = new Thickness(8, 0, 8, 0);
            Add(line, remaining, Dock.Right);
            line.Children.Add(Text(quote.Provider + " · " + quote.Model + "　" + yuan(quote.RateFen) + " / 百万 Token"));
            content.Children.Add(line);
        }
        Action mode = () =>
        {
            caption.Text = quantity.IsChecked == true ? "需要用量（百万 Token）" : "预算上限（元）";
            input.Clear();
            error.Text = "";
            update();
        };
        quantity.Checked += (s, e) => mode();
        budget.Checked += (s, e) => mode();
        input.TextChanged += (s, e) => update();
        content.Children.Add(modes);
        content.Children.Add(caption);
        content.Children.Add(input);
        content.Children.Add(estimate);
        content.Children.Add(error);
        content.Children.Add(submit);
        mode();
        return content;
    }
}
