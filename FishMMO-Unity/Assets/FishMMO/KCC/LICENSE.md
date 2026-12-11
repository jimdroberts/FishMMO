# Kinematic Character Controller: licence notice

- Component: Kinematic Character Controller (KCC), the `KinematicCharacterController` namespace in
  `Assets/KinematicCharacterController/Core/` and its editor scripts in `Core/Editor/`, plus the humanoid animation clips
  of its root-motion walkthrough that FishMMO's characters use.
- Author: Philippe St-Amand.
- Source: Unity Asset Store, asset 99131, free:
  <https://assetstore.unity.com/packages/tools/physics/kinematic-character-controller-99131>
- Version FishMMO's copy is based on: 3.4.4.
- Terms: Standard Unity Asset Store EULA, <https://unity.com/legal/as-terms>. The store lists the licence type as
  "Extension Asset": a single-seat licence for up to two computers (EULA section 2.3.2), so every developer needs their
  own copy from the Asset Store.

## What the EULA allows, and what FishMMO does

- Modifying the asset is allowed (EULA sections 6 and 2.2.1(e)). FishMMO changes KCC substantially: client prediction
  and FishNet code generation support, a collision seam (`IMotorCollision`) that lets the motor query Unity Physics,
  Unity-object writes held back during a step so motors can step on worker threads, and more. Each change is marked
  `FISHMMO EDIT` in the source.
- Distributing it is allowed only as incorporated and embedded in a built product (sections 2.2.1(a) and (b)). Built
  FishMMO clients and servers embed the patched KCC.
- The EULA grants no right to distribute the asset as source (sections 2.2.1.1(d) and 9.2). **FishMMO's repository
  therefore contains none of KCC's files, nor FishMMO's own file that follows KCC's code line for line
  (`MotorKernel.cs`, below).**

## How FishMMO's copy is made

KCC lives where the Asset Store package puts it, `Assets/KinematicCharacterController/`, and git ignores that folder.
Each developer downloads KCC from the Asset Store, and FishMMO builds its copy there:

1. Add Kinematic Character Controller to your assets on the Asset Store (free).
2. In any Unity project, open Window > Package Manager > My Assets, select it and press **Download**. Importing it is not
   needed (an import is fine too: the patch is then applied to it in place).
3. Apply FishMMO's patch, either:
   - before opening the project, with the FishMMO-Installer: Unity & Build > Set up Kinematic Character Controller
     (or `--component kcc`; set `FISHMMO_KCC_PACKAGE` to the downloaded `.unitypackage` if it is not in the default
     Asset Store download folder); or
   - in the Unity editor: FishMMO > Kinematic Character Controller > Set Up (Apply Patch).

The patch is `Patcher/FishMMO.kccpatch`. For every KCC file FishMMO uses, it lists which lines of the original to copy
and which of FishMMO's own lines go between them, with SHA-256 checks of the original and of the result. Every line of
the original is copied from the developer's download, re-indented where FishMMO re-indented it, never written into the
patch. A line FishMMO changed a little (a renamed field, another type) is copied too and edited: the patch says which
runs of its characters to keep or drop and holds only the characters FishMMO put in. The `.meta` files come from the
package too (they keep its GUIDs); where FishMMO changed one (the jump clips' import settings), the patch holds the
change the same way.

An apply writes:

- `Core/` and `Core/Editor/`, patched, with two assembly definition references that put them into FishMMO's assembly
  definitions (`Runtime/` and `Editor/` in this folder);
- `APIReference.zip` and the three PDF manuals, unchanged;
- the twelve `Humanoid*.fbx` clips in `Walkthrough/15- Root motion example/EthanCharacter/Animation/`;
- outside this folder, `Assets/FishMMO/Shared/Collision/MotorKernel.cs` and its `.meta`: the server's compiled (Burst)
  motor step, a port of the motor's and controller's methods that follows KCC's code line for line. Git ignores both
  files. The patch makes `MotorKernel.cs` the same way, from lines of the package's scripts (copied, re-indented or
  edited) and FishMMO's own lines; its `.meta` is FishMMO's own and keeps the file's GUID.

It removes the rest of the package's samples (`Examples/`, `ExampleCharacter/`, `Walkthrough/`): their scripts
implement KCC's interfaces as the package ships them, which FishMMO's changes alter, so they do not compile here.

FishMMO's own KCC files, tracked in this folder (`Assets/FishMMO/KCC/`): `Runtime/` (the `KinematicCharacterController`
assembly definition, `MotorCollision.cs`, `MotorQueryShadow.cs`, `KinematicCharacterMotor.Kernel.cs`), `Editor/` (the
editor assembly definition), `Patcher/` and this notice.

Maintainers who change KCC or `MotorKernel.cs`: edit the files in `Assets/KinematicCharacterController/` or
`Assets/FishMMO/Shared/Collision/MotorKernel.cs`, then run FishMMO > Kinematic Character Controller > Build Patch From
Working Copy and commit the new `Patcher/FishMMO.kccpatch` (git ignores the edited files themselves). The unit test
`KccPatchTests.TheCommittedPatch_MakesThisProjectsKccFiles` fails while the patch and the files disagree.

This notice records the third-party terms only. It does not place KCC under FishMMO's MIT licence, which covers
first-party FishMMO code (including the patcher and FishMMO's own lines in the patch). All third-party components are
listed in `THIRD-PARTY-NOTICES.md` at the repository root.
