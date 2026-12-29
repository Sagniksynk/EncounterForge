# Playtest notes

These observations are leads for investigation, not verified defects or evidence that every setup behaves the same way.

## Environment

On Windows, Unity 6000.6.5f1 was used with local commit `971b5e0` and a modified `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`. The tagged source preview and a clean import were not tested. The EditMode suite reported 5 passed, 0 failed and 0 skipped.

## Aborted run report

Follow the README to open CapsuleDemo and launch Wave 2. After gameplay is visible for several seconds, stop Play mode and inspect the run report. In two manual runs the aborted report showed 0.0 seconds despite a longer observed run. One report showed 3 spawned, 2 killed and 60 HP left; the other showed 3 spawned, 1 killed and 0 HP left. A click used to focus the Game view may also have attacked.

The expected duration and HP values on abort, and the cause of the observed values, are not yet established. A useful next step is to reproduce on a clean checkout, compare with a completed run, and record the Unity version, commit, steps and report.

## Other observation

During scene loading Unity once logged an invalid BatchDrawCommand. Its cause and persistence are unknown; no console errors were visible during the later manual run.
