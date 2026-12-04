# Bằng chứng quy trình làm bằng AI (#179)

Tài liệu này ghi **những gì đã thật sự chạy**, không mô tả lý thuyết. Số liệu lấy bằng `gh` ngày 2026-12-04. Quy trình gốc: [`docs/WORKFLOW.md`](../WORKFLOW.md), hướng dẫn agent: [`AGENTS.md`](../../AGENTS.md). Bằng chứng MCP: [`mcp/README.md`](mcp/README.md).

## 1. Vòng một việc: issue → branch → Draft PR → CI → auto-merge

1. Trưởng nhóm chạy skill `/fbus-plan` ⇒ issue có tiêu chí nghiệm thu, `BR-xx`, mã lỗi, phụ thuộc, người nhận (mục 3).
2. Thành viên (hoặc agent) nhận prompt **"làm issue #N"** và làm theo [`AGENTS.md`](../../AGENTS.md) §"Working on an issue":
   1. `gh issue view N --comments`: đọc tiêu chí, `BR-xx`, phụ thuộc; phụ thuộc còn mở ⇒ dừng, báo người dùng.
   2. Chỉ đọc đúng phần spec issue nhắc tới (grep `BR-xx` trong `02-BUSINESS-RULES.md`, endpoint trong `05-API-SPEC.md`…).
   3. Tìm file qua `docs/TREE.md`, chép pattern của feature gần nhất.
   4. `git checkout -b feat/N-…`; viết test cho **mọi** tiêu chí và mã lỗi; chạy đúng lệnh như CI ở máy.
   5. `node scripts/tree.mjs`, commit (Conventional Commits), push, mở **Draft PR** có `Closes #N` (thiếu tiêu chí ⇒ `Related #N`).
3. Người làm chuyển PR sang **Ready** ⇒ workflow `auto-merge.yml` bật `gh pr merge --auto --squash` ⇒ chỉ merge khi CI xanh.

Ví dụ thật trong Phase 6: prompt "làm issue #176" ⇒ agent đọc #176 và `BR-28`/`BR-29`/`BR-30`, chép pattern `DatabaseSeeder`, viết `DemoScenarioSeeder` + 5 test (Dev-only, cờ tắt, chạy lại không nhân đôi, không ghi đè tọa độ, gợi ý ra đúng kịch bản), chạy `dotnet test backend` (459/459) + `dotnet format --verify-no-changes`, mở Draft [#182](https://github.com/BangSonChau/FBus_J7/pull/182). Agent cũng ghi lại vào PR một test có sẵn bị lỗi khi chạy riêng lẻ, thay vì giấu.

## 2. Kiểm soát đầu ra của AI

Không có dòng code nào do AI viết vào được `main` nếu chưa qua các chốt sau (cấu hình ở [`ci.yml`](../../.github/workflows/ci.yml), [`auto-merge.yml`](../../.github/workflows/auto-merge.yml), bảo vệ nhánh `main` bắt buộc 2 check):

| Chốt | Chặn cái gì |
| :--- | :--- |
| Draft PR | AI mở PR ở Draft; chỉ người chuyển Ready mới có thể merge |
| Job `backend` | `dotnet format --verify-no-changes` → `dotnet build` → `dotnet test` (xUnit + Testcontainers PostgreSQL 18 thật, gồm test concurrency ghế cuối, `BR-09`, thuật toán gợi ý) |
| Job `frontend` | `docs/TREE.md` khớp repo → `lint` (oxlint, cấm warning) → `typecheck` → `format:check` → `build` → Playwright e2e (desktop + mobile) |
| Auto-merge | `--auto --squash`: chỉ merge khi cả `backend` và `frontend` xanh |
| Tiêu chí nghiệm thu = test | Issue liệt kê từng tiêu chí và mã lỗi; PR phải có test cho từng dòng |

**CI đã chặn thật** (Phase 4–6): 2/24 PR bị đỏ rồi mới sửa xong.
- [#143](https://github.com/BangSonChau/FBus_J7/pull/143) (#136, tọa độ trạm): run [47166076320](https://github.com/BangSonChau/FBus_J7/actions/runs/47166076320) đỏ ở `backend → dotnet test`.
- [#184](https://github.com/BangSonChau/FBus_J7/pull/184) (#172, `NO_SOLUTION`): run [47281987715](https://github.com/BangSonChau/FBus_J7/actions/runs/47281987715) đỏ ở cả `backend → dotnet test` và `frontend → test:e2e`.

## 3. Bảng truy vết thật Phase 4–6

Cột "CI đỏ/tổng" = số lần CI đỏ trên tổng số lần chạy của branch đó.

| Phase | Issue | PR | Tác giả | CI run cuối | CI đỏ/tổng | Commit trên `main` |
| :---: | :--- | :--- | :--- | :--- | :---: | :--- |
| 4 | #134 | [#141](https://github.com/BangSonChau/FBus_J7/pull/141) | BangSonChau | [47158837285](https://github.com/BangSonChau/FBus_J7/actions/runs/47158837285) ✅ | 0/1 | [`83f666f`](https://github.com/BangSonChau/FBus_J7/commit/83f666f) |
| 4 | #135 | [#142](https://github.com/BangSonChau/FBus_J7/pull/142) | xuannhj | [47162585876](https://github.com/BangSonChau/FBus_J7/actions/runs/47162585876) ✅ | 0/1 | [`4ef6422`](https://github.com/BangSonChau/FBus_J7/commit/4ef6422) |
| 4 | #136 | [#143](https://github.com/BangSonChau/FBus_J7/pull/143) | thanhthaobn | [47169195236](https://github.com/BangSonChau/FBus_J7/actions/runs/47169195236) ✅ | 1/2 | [`c6f984b`](https://github.com/BangSonChau/FBus_J7/commit/c6f984b) |
| 4 | #137 | [#144](https://github.com/BangSonChau/FBus_J7/pull/144) | Tran-Trong-Nhan | [47166697228](https://github.com/BangSonChau/FBus_J7/actions/runs/47166697228) ✅ | 0/1 | [`7c64bc7`](https://github.com/BangSonChau/FBus_J7/commit/7c64bc7) |
| 4 | #138 | [#145](https://github.com/BangSonChau/FBus_J7/pull/145) | thanhthaobn | [47166971386](https://github.com/BangSonChau/FBus_J7/actions/runs/47166971386) ✅ | 0/1 | [`1204cba`](https://github.com/BangSonChau/FBus_J7/commit/1204cba) |
| 4 | #140 | [#147](https://github.com/BangSonChau/FBus_J7/pull/147) | BangSonChau | [47171871625](https://github.com/BangSonChau/FBus_J7/actions/runs/47171871625) ✅ | 0/1 | [`cb40ac8`](https://github.com/BangSonChau/FBus_J7/commit/cb40ac8) |
| 4 | #139 | [#148](https://github.com/BangSonChau/FBus_J7/pull/148) | xuannhj | [47174677842](https://github.com/BangSonChau/FBus_J7/actions/runs/47174677842) ✅ | 0/1 | [`34056eb`](https://github.com/BangSonChau/FBus_J7/commit/34056eb) |
| 4 | #149 | [#150](https://github.com/BangSonChau/FBus_J7/pull/150) | BangSonChau | [47180364021](https://github.com/BangSonChau/FBus_J7/actions/runs/47180364021) ✅ | 0/2 | [`9f68084`](https://github.com/BangSonChau/FBus_J7/commit/9f68084) |
| 4 | #152 | [#155](https://github.com/BangSonChau/FBus_J7/pull/155) | BangSonChau | [47199523595](https://github.com/BangSonChau/FBus_J7/actions/runs/47199523595) ✅ | 0/1 | [`5fc7868`](https://github.com/BangSonChau/FBus_J7/commit/5fc7868) |
| 4 | #153 | [#156](https://github.com/BangSonChau/FBus_J7/pull/156) | BangSonChau | [47201840250](https://github.com/BangSonChau/FBus_J7/actions/runs/47201840250) ✅ | 0/1 | [`e376d2c`](https://github.com/BangSonChau/FBus_J7/commit/e376d2c) |
| 4 | #154 | [#157](https://github.com/BangSonChau/FBus_J7/pull/157) | BangSonChau | [47204875473](https://github.com/BangSonChau/FBus_J7/actions/runs/47204875473) ✅ | 0/1 | [`74b7a0f`](https://github.com/BangSonChau/FBus_J7/commit/74b7a0f) |
| 5 | #159 | [#164](https://github.com/BangSonChau/FBus_J7/pull/164) | BangSonChau | [47208310538](https://github.com/BangSonChau/FBus_J7/actions/runs/47208310538) ✅ | 0/1 | [`61aa79f`](https://github.com/BangSonChau/FBus_J7/commit/61aa79f) |
| 5 | #160 | [#165](https://github.com/BangSonChau/FBus_J7/pull/165) | BangSonChau | [47213079700](https://github.com/BangSonChau/FBus_J7/actions/runs/47213079700) ✅ | 0/1 | [`3a3c1cf`](https://github.com/BangSonChau/FBus_J7/commit/3a3c1cf) |
| 5 | #161 | [#166](https://github.com/BangSonChau/FBus_J7/pull/166) | BangSonChau | [47215716066](https://github.com/BangSonChau/FBus_J7/actions/runs/47215716066) ✅ | 0/1 | [`ac77f0e`](https://github.com/BangSonChau/FBus_J7/commit/ac77f0e) |
| 5 | #162 | [#167](https://github.com/BangSonChau/FBus_J7/pull/167) | BangSonChau | [47218371109](https://github.com/BangSonChau/FBus_J7/actions/runs/47218371109) ✅ | 0/1 | [`d66ca49`](https://github.com/BangSonChau/FBus_J7/commit/d66ca49) |
| 5 | #163 | [#168](https://github.com/BangSonChau/FBus_J7/pull/168) | BangSonChau | [47222453788](https://github.com/BangSonChau/FBus_J7/actions/runs/47222453788) ✅ | 0/1 | [`c87e575`](https://github.com/BangSonChau/FBus_J7/commit/c87e575) |
| 6 | #170 | [#181](https://github.com/BangSonChau/FBus_J7/pull/181) | BangSonChau | [47277105213](https://github.com/BangSonChau/FBus_J7/actions/runs/47277105213) ✅ | 0/1 | [`d52ed15`](https://github.com/BangSonChau/FBus_J7/commit/d52ed15) |
| 6 | #176 | [#182](https://github.com/BangSonChau/FBus_J7/pull/182) | BangSonChau | [47278648511](https://github.com/BangSonChau/FBus_J7/actions/runs/47278648511) ✅ | 0/1 | [`9435e23`](https://github.com/BangSonChau/FBus_J7/commit/9435e23) |
| 6 | #171 | [#183](https://github.com/BangSonChau/FBus_J7/pull/183) | Tran-Trong-Nhan | [47278972301](https://github.com/BangSonChau/FBus_J7/actions/runs/47278972301) ✅ | 0/1 | [`d15fbcf`](https://github.com/BangSonChau/FBus_J7/commit/d15fbcf) |
| 6 | #172, #174 | [#184](https://github.com/BangSonChau/FBus_J7/pull/184) | Tran-Trong-Nhan | [47282626879](https://github.com/BangSonChau/FBus_J7/actions/runs/47282626879) ✅ | 1/2 | [`a92e44d`](https://github.com/BangSonChau/FBus_J7/commit/a92e44d) |
| 6 | #173 | [#185](https://github.com/BangSonChau/FBus_J7/pull/185) | BangSonChau | [47280950392](https://github.com/BangSonChau/FBus_J7/actions/runs/47280950392) ✅ | 0/1 | [`bd6cd32`](https://github.com/BangSonChau/FBus_J7/commit/bd6cd32) |
| 6 | #173 | [#186](https://github.com/BangSonChau/FBus_J7/pull/186) | BangSonChau | [47281669588](https://github.com/BangSonChau/FBus_J7/actions/runs/47281669588) ✅ | 0/1 | [`1e651e4`](https://github.com/BangSonChau/FBus_J7/commit/1e651e4) |
| 6 | #177 | [#187](https://github.com/BangSonChau/FBus_J7/pull/187) | BangSonChau | [47282764053](https://github.com/BangSonChau/FBus_J7/actions/runs/47282764053) ✅ | 0/1 | [`c54b150`](https://github.com/BangSonChau/FBus_J7/commit/c54b150) |
| 6 | #178 | [#189](https://github.com/BangSonChau/FBus_J7/pull/189) | BangSonChau | [47287694063](https://github.com/BangSonChau/FBus_J7/actions/runs/47287694063) ✅ | 0/1 | [`6ba1fb0`](https://github.com/BangSonChau/FBus_J7/commit/6ba1fb0) |

Ghi chú: #174 (FE thẻ thiếu xe) được làm chung trong [#184](https://github.com/BangSonChau/FBus_J7/pull/184) và đóng tay. #173 có thêm PR dọn [#186](https://github.com/BangSonChau/FBus_J7/pull/186), thay kiểu dữ liệu khai tay bằng kiểu sinh từ schema sau khi #171 merge. #169 là việc của trưởng nhóm (chốt quyết định), không có PR.

## 4. Log một lần chạy `/fbus-plan` (2026-12-04)

**Đầu vào:** ảnh nhận xét của hội đồng + lệnh của trưởng nhóm: "đọc nhận xét của các thầy cô hôm nay và giúp tôi viết plan và chia task". Agent nạp skill [`.agents/skills/fbus-plan/SKILL.md`](../../.agents/skills/fbus-plan/SKILL.md) với tham số:

> Nhận xét của thầy cô (ảnh) thành backlog cải thiện: (1) màn hình so sánh trước/sau khi đề xuất đổi xe, giải thích ai được phục vụ và chi phí tăng; (2) kịch bản kiểm chứng thiếu xe, nhiều chuyến tranh cùng xe, sai lệch ETA; (3) bằng chứng cấu hình/chạy MCP; (4) log/bằng chứng chạy skill & AI-assisted workflow; (5) chạy lại bản đồ, thuật toán và test trong lúc demo.

**Bước 1, đọc:** `docs/TEAM.md`; `gh issue list --state open` (không còn issue mở); `gh label list`; milestones (Phase 1–5 đã xong); `BR-29` trong `02-BUSINESS-RULES.md`; §6.5 `05-API-SPEC.md`; Flow 8 trong `demo-workflows.md`; `docs/WORKFLOW.md` §3 (ID project).

**Bước 4, bảng đề xuất trình trưởng nhóm (nguyên văn, rút cột "Lý do"):**

| # | Tiêu đề | Loại | Size | Priority | Phụ thuộc | BR | Người nhận |
|---|---|---|---|---|---|---|---|
| 1 | [Trưởng nhóm] Chốt các quyết định mở của Phase 6 | lead-todo | S | P0 | — | BR-29 | BangSonChau |
| 2 | Docs: BR-30 so sánh trước/sau, mở rộng §6.5 API, `F-24`, cập nhật US-11, demo flow | docs | M | P0 | 1 | BR-29, 30 | xuannhj |
| 3 | API: `comparison` trước/sau trong `GET /admin/vehicle-suggestions` | backend | L | P0 | 2 | BR-29, 30 | Tran-Trong-Nhan |
| 4 | API: gợi ý `NO_SOLUTION` (thiếu xe) + test tranh xe, ETA lệch | backend | M | P1 | 3 | BR-29, 30 | Sonness1304 |
| 5 | FE: màn hình So sánh Trước/Sau | frontend | L | P1 | 3 | BR-30 | thanhthaobn |
| 6 | FE: thẻ "chưa giải quyết được" (thiếu xe) + cảnh báo ETA lệch | frontend | S | P1 | 4, 5 | BR-30 | xuannhj |
| 7 | E2E Playwright: thiếu xe, tranh xe, ETA lệch | test | M | P1 | 4, 5, 6 | BR-29 | thanhthaobn |
| 8 | Seed dữ liệu demo (Dev only) | backend | M | P1 | 1 | BR-28, 29 | Sonness1304 |
| 9 | Runbook demo + `npm run demo:check` | docs/tooling | M | P1 | 7, 8 | — | xuannhj |
| 10 | Bằng chứng MCP | docs | M | P1 | 8 | — | BangSonChau |
| 11 | Bằng chứng quy trình AI | docs | M | P1 | — | — | Tran-Trong-Nhan |

Kèm tổng điểm size theo người, label/milestone sẽ tạo, tiêu chí nghiệm thu đầy đủ của 3 issue khó nhất và 5 câu hỏi cần trưởng nhóm quyết. Agent **dừng chờ duyệt**. Trưởng nhóm trả lời: "duyệt nha bạn".

**Bước 5, lệnh đã chạy sau khi duyệt:**

```bash
gh label create "phase-6" --color FEF2C0
gh api repos/BangSonChau/FBus_J7/milestones -f title="Phase 6 — Trình diễn & Kiểm chứng"
# với mỗi issue, theo thứ tự phụ thuộc (issue gốc trước để điền được số # thật):
gh issue create --title "<title>" --body-file <body.md> --label "phase-6,<loại>,size:<S|M|L>" \
  --milestone "Phase 6 — Trình diễn & Kiểm chứng" --assignee <username>
ITEM=$(gh project item-add 6 --owner BangSonChau --url <issue_url> --format json --jq .id)
gh project item-edit --project-id PVT_kwHOBbnq3c4Bt31o --id $ITEM --field-id <Status> --single-select-option-id <Todo>
gh project item-edit ... <Size> ... ; gh project item-edit ... <Priority> ...
gh issue comment 170 --body "⏳ Cần trưởng nhóm làm trước: #169"   # và #176
```

**Kết quả:** issue #169–#179, cùng issue tổng #180 (checklist theo người). Khi nhóm còn 2 người, trưởng nhóm duyệt chia lại và agent chạy `gh issue edit <n> --remove-assignee … --add-assignee …` cho 8 issue rồi cập nhật #180.

## 5. Log một lần chạy `/fbus-status` (2026-12-04)

Agent nạp [`.agents/skills/fbus-status/SKILL.md`](../../.agents/skills/fbus-status/SKILL.md), chạy `gh issue list --milestone …`, `gh pr list --state all`, `gh run list --branch main --limit 3`, `git ls-remote --heads origin`, `gh project item-list 6 …`. Báo cáo (nguyên văn):

> ## Tiến độ FBus_J7 — 2026-12-04
> 🟢 main: xanh (3 lần chạy gần nhất đều success)
> ### Phase
> Phase 1–5: xong. **Phase 6: 0/11** issue con xong. Chưa ai tạo branch hay PR.
> ### Kẹt
> Chưa có chỗ kẹt. Riêng #169 (bạn) đang chặn #170 và #176. Theo phân công cũ, 7/11 issue đang giao cho 3 người đã rời nhóm.
> ### Đồng bộ project
> 0 item cập nhật. Cả 12 issue vẫn ở Todo, đúng với hiện trạng.
>
> ## Chia lại cho 2 người
> Đường găng là **#170 → #171 → (#172, #173) → #174 → #175 → #177**. … **Sơn** (10 điểm): #169, #170, #176, #173, #177. **Nhân** (12 điểm): #171, #172, #178, #174, #175, #179.
> ### Nên làm ngay
> 1. **Sơn:** comment chốt quyết định vào #169 rồi đóng issue. 2. **Nhân:** `làm issue #171`. 3. Cho tôi đồng ý để **assign lại 7 issue** …

Skill chỉ được đổi cột Status trên project; việc assign lại chỉ chạy sau khi trưởng nhóm trả lời "duyệt, assign lại và cập nhật #180 nha".

## 6. Vì sao gợi ý đổi xe **không** dùng LLM

Hội đồng nhận xét: "Chưa thấy LLM; đề xuất xe dùng thuật toán gán tối ưu." Đây là **lựa chọn có chủ đích**:

- **Phải xác định:** cùng dữ liệu thì cùng kết quả. LLM có thể trả khác nhau giữa các lần gọi; Admin không thể tin một gợi ý đổi xe "lúc có lúc không".
- **Phải kiểm chứng được:** mỗi gợi ý kèm con số (người được phục vụ, tiền xăng, giờ đến) tính theo công thức `BR-29`/`BR-30`. Test so sánh với công thức, không cần người đọc lại.
- **Không bao giờ làm mất chỗ:** ràng buộc cứng, không phải "thường đúng". Bài toán **gán chi phí nhỏ nhất** (thuật toán Hungarian, [`AssignmentSolver.cs`](../../backend/FBus.Api/Features/Vehicles/Services/AssignmentSolver.cs)) theo nhóm (ngày, khung giờ, chiều), có cột "giữ xe hiện tại" nên kết quả không bao giờ tệ hơn hiện trạng.
- **Bất biến có test** ([`VehicleSuggestionsIntegrationTests.cs`](../../backend/FBus.Tests/Features/Vehicles/VehicleSuggestionsIntegrationTests.cs), [`AssignmentSolverTests.cs`](../../backend/FBus.Tests/Features/Vehicles/AssignmentSolverTests.cs)): `NeverSuggestsVehicleSmallerThanBookedSeats`, `TwoTripsSameSlot_NeverShareOneVehicle`, `KeepCurrent_WhenNothingIsBetter`, `Comparison_MultiTripInvariant_NeverReducesServedCount`, `VehicleContention_TwoRescueTripsOneLargeVehicle_AssignsOneAndMarksOtherNoSolution`, `EtaWarning_EmitsMessageAboveThresholdAndNullAtOrBelowThreshold`.
- **Rẻ và nhanh:** vài chuyến × vài xe, tính trong mili giây ngay khi Admin mở trang; không tốn phí API, không cần mạng.

AI được dùng ở **quá trình làm ra** sản phẩm (lập kế hoạch, viết code, test, tài liệu, chạy trình duyệt qua MCP), còn quyết định trong sản phẩm do thuật toán có thể chứng minh đảm nhận. Đầu ra của AI luôn qua các chốt ở mục 2.
