using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace Woody;

/// <summary>
/// Ações humanizadas: digitação char-by-char, movimento Bézier do mouse, scroll por steps.
/// Extensões estáticas para locator/page do Playwright.
/// </summary>
public static class HumanizedActions
{
    public static async Task TypeHumanizedAsync(
        this ILocator locator,
        string text,
        int minDelayMs = 30,
        int maxDelayMs = 120,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(text)) return;

        // FocusAsync em vez de ClickAsync: evita disparar onClick/onFocus de dropdowns
        await locator.FocusAsync();

        try
        {
            // PressSequentiallyAsync is unicode-safe (@, ç, ã, password symbols) and emits
            // keydown/keypress/input correctly — reactive frameworks detect it normally.
            await locator.PressSequentiallyAsync(text, new LocatorPressSequentiallyOptions
            {
                Delay = Random.Shared.Next(minDelayMs, maxDelayMs)
            });
        }
        catch (PlaywrightException)
        {
            // Fallback: direct injection (same behavior as xUnit test that works)
            await locator.FillAsync(text);
        }

        await Task.Delay(Random.Shared.Next(50, 200), ct);
    }

    public static async Task MoveBezierAsync(
        this IPage page,
        float fromX, float fromY,
        float toX, float toY,
        int steps = 20,
        CancellationToken ct = default)
    {
        float cp1X = fromX + (toX - fromX) * 0.3f + (float)Random.Shared.Next(-120, 121);
        float cp1Y = fromY + (toY - fromY) * 0.3f + (float)Random.Shared.Next(-120, 121);
        float cp2X = fromX + (toX - fromX) * 0.7f + (float)Random.Shared.Next(-120, 121);
        float cp2Y = fromY + (toY - fromY) * 0.7f + (float)Random.Shared.Next(-120, 121);

        for (int i = 0; i <= steps; i++)
        {
            ct.ThrowIfCancellationRequested();
            float t = i / (float)steps;
            float x = CubicBezier(t, fromX, cp1X, cp2X, toX);
            float y = CubicBezier(t, fromY, cp1Y, cp2Y, toY);
            await page.Mouse.MoveAsync(x, y);
            if (i < steps)
                await Task.Delay(Random.Shared.Next(1, 7), ct);
        }
    }

    public static async Task ClickHumanizedAsync(
        this IPage page,
        ILocator locator,
        CancellationToken ct = default)
    {
        // ScrollIntoViewIfNeeded: garante que elemento fora da viewport seja visível
        await locator.ScrollIntoViewIfNeededAsync();

        var box = await locator.BoundingBoxAsync();
        if (box == null)
            throw new InvalidOperationException("Elemento não visível para clique humanizado.");

        float marginX = box.Width * 0.2f;
        float marginY = box.Height * 0.2f;
        float targetX = box.X + marginX + (float)Random.Shared.NextDouble() * (box.Width - 2 * marginX);
        float targetY = box.Y + marginY + (float)Random.Shared.NextDouble() * (box.Height - 2 * marginY);

        float currentX = 100 + Random.Shared.Next(0, 1700);
        float currentY = 100 + Random.Shared.Next(0, 800);

        await page.MoveBezierAsync(currentX, currentY, targetX, targetY, 15 + Random.Shared.Next(10), ct);
        await Task.Delay(Random.Shared.Next(80, 250), ct);
        await page.Mouse.ClickAsync(targetX, targetY);
        await Task.Delay(Random.Shared.Next(50, 150), ct);
    }

    public static async Task ScrollHumanizedAsync(
        this IPage page,
        int pixels,
        CancellationToken ct = default)
    {
        int absPixels = Math.Abs(pixels);
        int direction = Math.Sign(pixels);
        int scrolled = 0;

        while (scrolled < absPixels)
        {
            ct.ThrowIfCancellationRequested();
            int step = Math.Min(40 + Random.Shared.Next(40), absPixels - scrolled);
            await page.Mouse.WheelAsync(0, direction * step);
            scrolled += step;
            if (scrolled < absPixels)
                await Task.Delay(Random.Shared.Next(40, 150), ct);
        }
        await Task.Delay(Random.Shared.Next(100, 300), ct);
    }

    private static float CubicBezier(float t, float p0, float p1, float p2, float p3)
    {
        float u = 1 - t;
        return (u * u * u * p0) + (3 * u * u * t * p1) + (3 * u * t * t * p2) + (t * t * t * p3);
    }
}
