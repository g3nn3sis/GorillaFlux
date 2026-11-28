using System;
using System.Collections.Generic;

namespace GorillaFlux.Core;

internal sealed class OwnedSetting<T>
{
    private readonly Func<T> _read;
    private readonly Action<T> _write;
    private T _baseline;
    private T _last;
    private bool _owned;

    internal OwnedSetting(Func<T> read, Action<T> write)
    {
        _read = read;
        _write = write;
        _baseline = read();
        _last = _baseline;
    }

    internal T Baseline
    {
        get
        {
            var current = _read();
            if (!_owned || !Equal(current, _last))
            {
                _baseline = current;
                _owned = false;
            }
            return _baseline;
        }
    }

    internal void Set(T value)
    {
        var current = _read();
        if (!_owned || !Equal(current, _last))
            _baseline = current;
        if (!Equal(current, value))
            _write(value);
        _last = _read();
        _owned = true;
    }

    internal void Restore()
    {
        if (_owned && Equal(_read(), _last))
            _write(_baseline);
        _owned = false;
    }

    private static bool Equal(T left, T right) => EqualityComparer<T>.Default.Equals(left, right);
}
