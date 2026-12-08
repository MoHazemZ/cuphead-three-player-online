# Cuphead 3P 0.8.0 release checks

- Compiled the production plugin and the portable project build successfully.
- Read the compiled PE metadata: Plugin.Version is 0.8.0.
- Compared all 36 source files: the version constant is the only production source change from the tested local candidate.
- Verified ZIP CRC and real RAR test/extraction. Both archives contain the same 44 files.
- Compared against the plum 0.7.10 package: only the online DLL and README differ. The plum artwork, DLC compatibility files, game assemblies and gameplay sprite sheets are preserved.
- Source mirror and packaged DLL/README/art bytes match their owning files. SHA256SUMS-0.8.0.txt contains current archive hashes.
- No fresh gameplay or internet test was run for this version-only promotion. Earlier local candidate gameplay/card/loss/reconnect checks are recorded in [the candidate checks](CANDIDATE-0.7.10-CHECKS.md); real internet remains unverified.
