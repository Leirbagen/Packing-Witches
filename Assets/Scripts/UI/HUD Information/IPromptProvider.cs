using System;
using System.Collections.Generic;

public enum RealInputAction
{
    Grab = InputController.Input.GRAB,
    Pack = InputController.Input.PACK,
    Rest = InputController.Input.REST,
    Rotate = InputController.Input.ROTATEDER
}

[Serializable]
public class ActionPromptEntry
{
    public bool enabled = true;
    public RealInputAction action;
    public string label;
}

public interface IPromptProvider
{
    void FillDefaultPrompts(List<ActionPromptEntry> lookPrompts, List<ActionPromptEntry> holdPrompts);
}