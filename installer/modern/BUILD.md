# Build the current installer

Run `scripts/build-modern-installer.ps1` on Windows with the .NET Framework 4.x C# compiler.

```powershell
./scripts/build-modern-installer.ps1 -CorePath <verified-engine.exe> -IconPath <InstallerIcon.ico> -CapsulePath <capsule.jpg> -OutputDirectory <new-output-directory>
```

The preserved patch engine, game icon and capsule image are external inputs; they are not downloaded or committed by this script. `build-inputs.json` identifies their required SHA256 values. The script uses the tracked UI source, game configuration and final-output manifest, then verifies every embedded resource. Existing build output is never overwritten. Updating the patch engine requires updating its hash and the final-output manifest together.

The executable's PE timestamp and module identifier may change on recompilation. Compare its embedded resources and behavior; do not treat a different rebuilt EXE hash as a change to the published ZIP. Publishing is a separate operation.