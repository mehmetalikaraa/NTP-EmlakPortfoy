using Emlak.Data;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>
/// Her iş için yeni bir <see cref="ServisKapsami"/> (kendi DbContext'iyle) açıp iş bitince kapatır.
/// Formlar uzun ömürlü DbContext tutmaz; eşzamanlı işlemlerde çakışma olmaz.
/// </summary>
public interface IServisCalistirici
{
    Task<T> CalistirAsync<T>(Func<ServisKapsami, CancellationToken, Task<T>> islem, CancellationToken ct = default);
    Task CalistirAsync(Func<ServisKapsami, CancellationToken, Task> islem, CancellationToken ct = default);
}

public sealed class ServisCalistirici : IServisCalistirici
{
    private readonly Func<ServisKapsami> _kapsamUretici;

    public ServisCalistirici(ServisFabrikasi fabrika) : this(KapsamUreticisi(fabrika)) { }

    private static Func<ServisKapsami> KapsamUreticisi(ServisFabrikasi fabrika)
    {
        ArgumentNullException.ThrowIfNull(fabrika);
        return fabrika.Olustur;
    }

    public ServisCalistirici(Func<ServisKapsami> kapsamUretici) { _kapsamUretici = kapsamUretici ?? throw new ArgumentNullException(nameof(kapsamUretici)); }

    public async Task<T> CalistirAsync<T>(Func<ServisKapsami, CancellationToken, Task<T>> islem, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(islem);
        using var kapsam = _kapsamUretici();
        return await islem(kapsam, ct).ConfigureAwait(true);
    }

    public async Task CalistirAsync(Func<ServisKapsami, CancellationToken, Task> islem, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(islem);
        using var kapsam = _kapsamUretici();
        await islem(kapsam, ct).ConfigureAwait(true);
    }
}
