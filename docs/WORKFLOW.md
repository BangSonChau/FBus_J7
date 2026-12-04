# WORKFLOW — Quy trình làm việc (`FBus_J7`)

## 1. Vòng đời một việc

```text
[Trưởng nhóm] /fbus-plan <phase> ─► duyệt bảng ─► issue được tạo & assign
        │
        ▼
[Thành viên] tạo branch feat/<số>-mo-ta ─► code + test ─► mở PR dạng Draft
        │
        ▼  (xong, test đủ tiêu chí nghiệm thu)
[Thành viên] chuyển PR sang "Ready for review"
        │
        ▼
[GitHub] workflow auto-merge bật auto-merge ─► CI (backend + frontend) xanh ─► tự squash merge, xóa branch, đóng issue
        │
        ▼
[Trưởng nhóm] /fbus-status hằng ngày ─► gỡ chỗ kẹt, giao thêm việc
```

Quy ước chi tiết (branch, commit, test, lỗi): [`CONVENTIONS.md`](CONVENTIONS.md).

### Người dùng AI (Claude Code, Codex, Cursor, Copilot…)
Hướng dẫn chung cho mọi AI nằm ở `AGENTS.md` (trỏ tới `CONVENTIONS.md` / `07-TECH-STACK.md`); `CLAUDE.md` chỉ import `AGENTS.md`. Skill nằm ở `.agents/skills/`. Khi nhờ AI làm issue, đưa số issue: `làm issue #12`.
Bằng chứng quy trình đã chạy thật (bảng truy vết Phase 4–6, log `/fbus-plan`, `/fbus-status`, các chốt kiểm soát đầu ra AI): [`evidence/ai-workflow.md`](evidence/ai-workflow.md).

### Skill cho trưởng nhóm
| Lệnh | Việc |
| :--- | :--- |
| `/fbus-plan 1` | Chia Phase 1 thành issue, đề xuất người nhận, chờ duyệt rồi tạo + assign |
| `/fbus-status` | Báo cáo tiến độ & chỗ kẹt, đồng bộ cột Status trên [Project #6](https://github.com/users/BangSonChau/projects/6) |

## 2. Thiết lập GitHub một lần (trưởng nhóm)

### Bước A — làm ngay
1. Thêm 4 thành viên làm collaborator (Settings → Collaborators, quyền **Write**) — họ phải push branch lên repo này, không dùng fork (auto-merge bỏ qua PR từ fork).
2. Repo settings + bảo vệ `main` (chưa bắt buộc check vì chưa có CI):
   ```bash
   gh api -X PATCH repos/BangSonChau/FBus_J7 \
     -F allow_auto_merge=true -F allow_squash_merge=true \
     -F allow_merge_commit=false -F allow_rebase_merge=false \
     -F delete_branch_on_merge=true

   gh api -X PUT repos/BangSonChau/FBus_J7/branches/main/protection --input - <<'EOF'
   {
     "required_status_checks": null,
     "enforce_admins": false,
     "required_pull_request_reviews": { "required_approving_review_count": 0 },
     "restrictions": null,
     "allow_force_pushes": false,
     "allow_deletions": false
   }
   EOF
   ```
3. *(Khuyến nghị)* Tạo fine-grained PAT (repo này; quyền **Contents: Read & write**, **Pull requests: Read & write**), lưu thành secret `AUTOMERGE_TOKEN`:
   ```bash
   gh secret set AUTOMERGE_TOKEN
   ```
   Không có secret này, merge do bot thực hiện **sẽ không kích hoạt CI trên `main`** sau merge (giới hạn của `GITHUB_TOKEN`), nên lỗi do 2 PR ghép nhau sẽ không bị phát hiện ngay.

### Bước B — ✅ đã làm (2026-11-30, issue #19)
`main` bắt buộc 2 check `backend` và `frontend` xanh mới được merge. Nếu cần đặt lại (PATCH không dùng được khi luật đang tắt — phải PUT cả cấu hình):
```bash
gh api -X PUT repos/BangSonChau/FBus_J7/branches/main/protection --input - <<'EOF'
{
  "required_status_checks": { "strict": false, "contexts": ["backend", "frontend"] },
  "enforce_admins": false,
  "required_pull_request_reviews": { "required_approving_review_count": 0 },
  "restrictions": null,
  "allow_force_pushes": false,
  "allow_deletions": false
}
EOF
```

## 3. GitHub Project (bảng todo)

Bảng: https://github.com/users/BangSonChau/projects/6 (project của user `BangSonChau`, số 6).

- `/fbus-plan` thêm mọi issue mới vào bảng (Status = Todo, Size, Priority).
- `/fbus-status` đồng bộ Status: có PR/branch ⇒ In progress; issue đóng ⇒ Done.
- Nên bật thêm trong bảng (⋯ → **Workflows**): *Item closed* → Done, *Pull request merged* → Done — để bảng tự cập nhật cả khi không chạy `/fbus-status`.

ID dùng cho `gh project item-edit`:

| Mục | ID |
| :--- | :--- |
| Project | `PVT_kwHOBbnq3c4Bt31o` |
| Field **Status** | `PVTSSF_lAHOBbnq3c4Bt31ozhr_CN8` — Todo `f75ad846`, In progress `47fc9ee4`, Done `98236657` |
| Field **Priority** | `PVTSSF_lAHOBbnq3c4Bt31ozhr_CT0` — P0 `41aa14b2`, P1 `89440cbc`, P2 `06735429` |
| Field **Size** | `PVTSSF_lAHOBbnq3c4Bt31ozhr_CT4` — S `0941dddc`, M `81e786e0`, L `96e4bbe9` |

Đổi/thêm option trong bảng ⇒ lấy lại ID bằng `gh project field-list 6 --owner BangSonChau --format json` và sửa bảng này.
