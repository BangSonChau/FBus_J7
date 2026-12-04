#!/usr/bin/env node
// Chạy lại thuật toán gợi ý đổi xe + bản đồ ngay trong buổi demo (#177): test backend rồi e2e, in bảng tóm tắt.
// Dùng: `npm run demo:check` trong frontend/ (hoặc `node scripts/demo-check.mjs` ở gốc repo). Cần Docker đang chạy.
import { spawnSync } from "node:child_process";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
// Build ra thư mục tạm ⇒ chạy được cả khi API đang mở để demo (không bị khóa file trong bin/).
const artifacts = join(tmpdir(), "fbus-demo-check");

const steps = [
  {
    name: "Backend: thuật toán gợi ý đổi xe, tuyến đường, dữ liệu demo",
    cwd: root,
    cmd: `dotnet test backend --artifacts-path "${artifacts}" --filter "FullyQualifiedName~Vehicles|FullyQualifiedName~Routing|FullyQualifiedName~DemoScenarioSeeder"`,
  },
  {
    name: "E2E: gợi ý đổi xe + So sánh, bản đồ tuyến, gợi ý hành trình, trạm",
    cwd: join(root, "frontend"),
    // Lọc theo tên file (regex) ⇒ spec mới có "vehicle-suggestion" trong tên tự được chạy.
    cmd: "npx playwright test vehicle-suggestion student-trips journey admin-stops",
  },
];

const results = [];
for (const step of steps) {
  console.log(`\n=== ${step.name}\n$ ${step.cmd}\n`);
  const started = Date.now();
  const { status } = spawnSync(step.cmd, {
    cwd: step.cwd,
    stdio: "inherit",
    shell: true,
  });
  results.push({
    name: step.name,
    ok: status === 0,
    seconds: Math.round((Date.now() - started) / 1000),
  });
}

console.log("\n=== Kết quả demo:check");
for (const r of results)
  console.log(
    `${r.ok ? "ĐẠT     " : "KHÔNG ĐẠT"}  ${String(r.seconds).padStart(4)}s  ${r.name}`,
  );
process.exit(results.every((r) => r.ok) ? 0 : 1);
