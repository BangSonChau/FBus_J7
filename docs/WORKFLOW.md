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

### Người dùng Claude Code
Claude tự đọc `CLAUDE.md` → `CONVENTIONS.md` / `07-TECH-STACK.md`. Khi nhờ Claude làm issue, đưa link/số issue: `làm issue #12`.

### Skill cho trưởng nhóm
| Lệnh | Việc |
| :--- | :--- |
| `/fbus-plan 1` | Chia Phase 1 thành issue, đề xuất người nhận, chờ duyệt rồi tạo + assign |
| `/fbus-status` | Báo cáo tiến độ & chỗ kẹt (chỉ đọc) |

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

### Bước B — sau khi issue "Scaffold backend, frontend & CI" merge
Bắt buộc 2 check `backend` và `frontend` xanh mới được merge:
```bash
gh api -X PATCH repos/BangSonChau/FBus_J7/branches/main/protection/required_status_checks \
  -F strict=false -f "contexts[]=backend" -f "contexts[]=frontend"
```

> **Trước Bước B**, PR chuyển sang Ready sẽ merge **ngay lập tức** (chưa có check nào để chờ). Vì vậy PR Scaffold phải giữ Draft cho tới khi CI của nó xanh.
