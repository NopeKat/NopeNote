namespace NopeNote.Core.Notes;

/// <summary>
/// 模型需要的本地化文案。界面层实现它，Core 只通过接口取值，
/// 因此模型可以在没有 WinUI 的测试项目里构造。
/// </summary>
public interface INoteDisplayText
{
    /// <summary>标题为空或仍是占位符时显示的“无标题”。</summary>
    string Untitled { get; }

    string Broken { get; }

    string Unreadable { get; }

    /// <summary>批量选择勾选框的无障碍名称。</summary>
    string SelectionCheckName { get; }
}
