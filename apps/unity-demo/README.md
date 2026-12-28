# Milestro Unity Demo

A Unity project showcasing Milestro's text components, rich text, vertical
writing, editable input, and world-space text.

## Run the demo

1. Download and extract `milestro-unity-demo.zip` from **GitHub Releases** or
   from a successful **GitHub Actions** run's **Artifacts** (Actions downloads
   require signing in to GitHub).
2. Add the extracted project to Unity Hub and open it with **Unity 6000.3.27f2**.
3. Open `Assets/Scenes/Demo.unity` and enter Play mode.

The archive includes the Milestro plugins. The first import requires network
access to download Unity packages and Git dependencies.

## Build from source

This directory contains the demo assets and project settings. Plugin sources
are maintained in `apps/unity-plugins/`.

After assembling the release plugins, run from the repository root:

```sh
python scripts/package_unity_demo.py --plugins build/unity-plugins --output build/milestro-unity-demo.zip --revision <commit-sha>
```

Use managed plugins and native libraries from the same revision.
