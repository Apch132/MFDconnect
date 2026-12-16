# EFB and WASM upstream license references

These unmodified upstream license/notice texts are collected as supplemental attribution, not proof of the exact versions or terms of SDK-bundled objects. The local MSFS SDK toolchain does not identify the upstream revisions of the archives used by this build. Do not treat the SDK or its proprietary components as MIT.

- [LLVM-libcxx.txt](LLVM-libcxx.txt): https://github.com/llvm/llvm-project/blob/644515a344480808c51cb1edfca896f1e96a8547/libcxx/LICENSE.TXT
- [LLVM-libcxxabi.txt](LLVM-libcxxabi.txt): https://github.com/llvm/llvm-project/blob/644515a344480808c51cb1edfca896f1e96a8547/libcxxabi/LICENSE.TXT
- [LLVM-compiler-rt.txt](LLVM-compiler-rt.txt): https://github.com/llvm/llvm-project/blob/644515a344480808c51cb1edfca896f1e96a8547/compiler-rt/LICENSE.TXT
- [WASI-LICENSE.txt](WASI-LICENSE.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/LICENSE
- [WASI-APACHE.txt](WASI-APACHE.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/LICENSE-APACHE
- [WASI-APACHE-LLVM.txt](WASI-APACHE-LLVM.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/LICENSE-APACHE-LLVM
- [WASI-MIT.txt](WASI-MIT.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/LICENSE-MIT
- [WASI-musl-COPYRIGHT.txt](WASI-musl-COPYRIGHT.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/libc-top-half/musl/COPYRIGHT
- [WASI-cloudlibc-LICENSE.txt](WASI-cloudlibc-LICENSE.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/libc-bottom-half/cloudlibc/LICENSE
- [WASI-musl-fts-COPYING.txt](WASI-musl-fts-COPYING.txt): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/fts/musl-fts/COPYING
- [WASI-musl-fts-NOTICE.md](WASI-musl-fts-NOTICE.md): https://github.com/WebAssembly/wasi-libc/blob/2500d480c4b19716678b00a28d8f8894a74ef2fc/fts/musl-fts/NOTICE.wasi-libc.md
- [MSFS-avionics-LICENSE.txt](MSFS-avionics-LICENSE.txt): https://github.com/microsoft/msfs-avionics-mirror/blob/366be5056166c639a2189e09e5af7143174fd910/LICENSE

The linked libc++, libc++abi and compiler-rt archive candidates are from the SDK toolchain. libc.a is consistent with WASI libc; the exact upstream derivation is not established. MSFS_WasmVersions.a is a proprietary SDK link input required by the MSFS 2024 WASM documentation. Only the compiled MFDConnect module is packaged, not these archives or the SDK. The @efb/efb-api 1.0.3 local package declares MIT but no standalone license was found. The avionics mirror license is included as a related upstream reference, not as the proven license for this API. The @microsoft/msfs-sdk global external is supplied by the simulator. The CHK application source and style are MFDConnect's own. Do not distribute sample application files.

SDK license: https://docs.flightsimulator.com/msfs2024/retail/introduction/sdk-eula/
EFB API: https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/efb/electronic-flight-bag-api/
WASM: https://docs.flightsimulator.com/msfs2024/retail/programming-apis/wasm/webassembly/

The SDK license does not identify these particular proprietary objects as redistributable. This reference collection does not clear redistribution. Review exact provenance and permissions before public distribution.
