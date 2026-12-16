\# 工作守则



1\. \*\*工作范围限制\*\*：所有代码、脚本、文档与构建工程均创建在 `E:\\\\NOmod\\\\H6J逆天导弹项目` 内；原始模型位于 `E:\\\\NOmod`（只读引用，不要覆盖原文件）。

2\. \*\*严禁修改游戏本体文件\*\*：不要修改 `D:\\\\Program Files (x86)\\\\steam\\\\steamapps\\\\common\\\\Nuclear Option\\\\NuclearOption\\\_Data\\\\` 下的任何原版文件。所有插件产物只输出到 `D:\\\\Program Files (x86)\\\\steam\\\\steamapps\\\\common\\\\Nuclear Option\\\\BepInEx\\\\plugins\\\\H6JNukeMissile\\\\`。

3\. \*\*严禁猜测游戏 API\*\*：编写任何 C# 代码前，必须先检查 `Assembly-CSharp.dll` 中的真实命名空间、类名、字段和方法签名。

4\. \*\*防止依赖污染\*\*：`.csproj` 中引用游戏 `Managed` 目录和 `BepInEx` 的 DLL 时，必须设置 `<Private>false</Private>`，禁止把游戏 DLL 复制到输出目录。

5\. \*\*按阶段推进\*\*：一次只执行用户指定的 Phase，完成当前阶段并输出报告/验证结果后，等待用户确认再进入下一阶段。

