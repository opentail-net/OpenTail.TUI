using System;
using System.Threading;
using System.Threading.Tasks;
using OpenTail.TUI.Core;

namespace OpenTail.TUI.Runtime;

/// <summary>
/// A message wrapper that routes an inner message back to the specific <see cref="SubModel{TModel}"/> that spawned it.
/// </summary>
public sealed record SubModelMsg(object Source, IMsg Inner) : IMsg;

/// <summary>
/// Embeds a child <see cref="IModel"/> (an "iframe") inside a parent <see cref="IModel"/>.
/// Manages coordinate bounds, focus routing, and command wrapping so that the child can
/// safely emit commands and receive the results without leaking to the parent.
/// </summary>
public sealed class SubModel<TModel> where TModel : IModel
{
    public TModel Model { get; private set; }
    private CellBuffer? _localBuffer;
    
    /// <summary>
    /// If true, keyboard events (KeyMsg) will be routed to the child model.
    /// </summary>
    public bool HasFocus { get; set; }
    
    public Rect LastArea { get; private set; }

    public SubModel(TModel initial)
    {
        Model = initial;
    }

    public Cmd? Init() => MapCmd(Model.Init());

    public Cmd? Update(IMsg msg)
    {
        // 1. Routed async command results
        if (msg is SubModelMsg subMsg && subMsg.Source == this)
        {
            return ApplyUpdate(subMsg.Inner);
        }

        // 2. Mouse events (route based on coordinates)
        if (msg is MouseMsg mouse && Contains(LastArea, mouse.X, mouse.Y))
        {
            return ApplyUpdate(TranslateMouse(mouse));
        }

        // 3. Keyboard events (route based on focus)
        if (HasFocus && msg is KeyMsg key)
        {
            return ApplyUpdate(key);
        }

        return null;
    }

    private Cmd? ApplyUpdate(IMsg msg)
    {
        var (newModel, cmd) = Model.Update(msg);
        Model = (TModel)newModel;
        return MapCmd(cmd);
    }

    public void View(Rect area, CellBuffer buffer)
    {
        LastArea = area;
        var local = RentLocalBuffer(area.Width, area.Height);
        local.Clear();
        Model.View(new Rect(0, 0, local.Width, local.Height), local);
        buffer.Blit(local, area);
    }

    private CellBuffer RentLocalBuffer(int width, int height)
    {
        width = Math.Max(0, width);
        height = Math.Max(0, height);
        if (_localBuffer is null || _localBuffer.Width != width || _localBuffer.Height != height)
            _localBuffer = new CellBuffer(width, height);

        return _localBuffer;
    }

    private MouseMsg TranslateMouse(MouseMsg mouse) =>
        mouse with
        {
            X = mouse.X - LastArea.X,
            Y = mouse.Y - LastArea.Y,
            TerminalWidth = Math.Max(0, LastArea.Width),
            TerminalHeight = Math.Max(0, LastArea.Height)
        };

    private Cmd? MapCmd(Cmd? cmd) => cmd is null ? null : Wrap(cmd);

    private Cmd Wrap(Cmd cmd) => async ct =>
    {
        var result = await cmd(ct).ConfigureAwait(false);
        return MapResult(result);
    };

    /// <summary>Routes a child's result back to the child. Batch and sequence results are unwrapped by
    /// MessageLoop, so their commands must be wrapped one by one; wrapping the batch itself handed it to the
    /// child, which ignored it and lost its commands. Quit is not the child's to route: it goes up to the app.</summary>
    private IMsg? MapResult(IMsg? result) => result switch
    {
        null => null,
        QuitMsg => result,
        BatchMsg batch => new BatchMsg(batch.Cmds.Select(Wrap).ToArray()),
        SequenceMsg sequence => new SequenceMsg(sequence.Cmds.Select(Wrap).ToArray()),
        _ => new SubModelMsg(this, result),
    };
    
    private static bool Contains(Rect r, int x, int y) 
        => x >= r.X && x < r.Right && y >= r.Y && y < r.Bottom;
}
