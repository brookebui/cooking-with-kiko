<img src="Assets/Kiko.png" alt="Kiko, a small blue character wearing a chef’s hat" width="100">

# Cooking with Kiko

Cooking with Kiko is designed as an augmented reality (AR) experience that guides you through recipes in your own kitchen. This demo uses virtual reality (VR) to show how it would work. Choose Lemon Pasta, let Kiko scan the kitchen for the tools you’ll need, then follow animated guides for zesting a lemon, saving starchy pasta water, draining the spaghetti, and tossing it with the sauce.

## Run the project

Open the project in Unity `6000.6.5f1` and load `Assets/Scenes/SampleScene.unity`. Enable the Meta XR Simulator runtime with OpenXR, then press **Play**. Click the simulator window to give it keyboard focus.

## Meta XR Simulator controls

| Keys | Action |
| --- | --- |
| **G** / **J** | Browse to the previous or next recipe. |
| **B** | Select Lemon Pasta, start the kitchen scan, or start cooking once the scan finishes. |
| **←** / **→** | Pan left or right during the kitchen scan. |
| **W A S D** | Move forward, left, backward, or right around the kitchen. |
| **Hold U** | Grab and carry the highlighted item when prompted. Release **U** to set it down or pour. |
| **Tap U** | Trigger a guided action when prompted, such as starting the zesting demonstration or reserving pasta water. |
| **T** | Press the simulated controller trigger while pointing at a UI button. |

With Unity’s **Game** view focused, **Enter** confirms the current opening action, **Esc** returns from the scan to recipes, and **Page Up** / **Page Down** browse cooking steps.

For pouring and draining, hold **U** while moving into position. Release it with the spaghetti box over the pot or the pot over the colander.
