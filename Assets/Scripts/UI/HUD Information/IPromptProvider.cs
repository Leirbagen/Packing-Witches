using System;
using System.Collections.Generic;

public enum RealInputAction
{
    Interact = InputController.Input.INTERACT,
    AltInteract = InputController.Input.ALTINTERACT,
    Rest = InputController.Input.REST,
    Drop = InputController.Input.DROP,
    Grab = InputController.Input.GRAB,
    StartDay = InputController.Input.STARTDAY,
    ShowProduct = 100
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
