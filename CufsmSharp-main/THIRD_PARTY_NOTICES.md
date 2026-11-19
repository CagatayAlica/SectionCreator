# Third-party notices

## CUFSM

The finite-strip equations and function decomposition in this C# implementation were derived from the MATLAB CUFSM source in `thinwalled/cufsm-git`, which is distributed under the MIT License.

Copyright (c) 2023 Benjamin W. Schafer.

The complete notice is included at `licenses/CUFSM-MIT.txt`.

## Math.NET Numerics 5.0.0

The standalone application uses Math.NET Numerics for managed matrix factorisation and eigendecomposition. Math.NET Numerics is distributed under the MIT License.

Copyright (c) 2002-2022 Math.NET.

The complete notice is included at `licenses/MATHNET-MIT.txt`.

## pyCUFSM

pyCUFSM (LGPL-3.0) is used only by the optional validation script to generate the historical Python reference result. It is not linked, copied, or required by the C# application at build or run time. The C# equations were implemented from the MIT-licensed MATLAB CUFSM source and checked numerically against pyCUFSM.

## MATLAB Runtime and compiled CUFSM validation

The optional macOS validation workflow can execute a separately installed official CUFSM v5.66 component with a separately installed MATLAB Runtime. Neither MATLAB Runtime, MathWorks headers/binaries, the CUFSM installer, nor the compiled CUFSM application is redistributed in this repository or linked into the C# product. The committed C++ validation host is original MIT-licensed project source; it compiles only when a user supplies the installed Runtime headers and libraries.
