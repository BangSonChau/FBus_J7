---
name: fbus-status
description: Báo cáo nhanh tiến độ FBus_J7 cho trưởng nhóm — ai đang làm gì, PR/issue nào bị kẹt, main có đỏ không, phase còn bao nhiêu việc — và đồng bộ cột Status trên GitHub Project #6. Dùng khi gõ /fbus-status hoặc hỏi "tiến độ thế nào", "ai đang kẹt", "đồng bộ project".
---

# /fbus-status

Báo cáo tiến độ bằng tiếng Việt, ngắn gọn. Thay đổi **duy nhất** được phép: trường **Status** của item trên GitHub Project #6 (bước Đồng bộ). Không comment, không gắn label, không assign, không sửa issue/PR.

## Đồng bộ GitHub Project #6

ID project/trường/option: `docs/WORKFLOW.md` §3.

```bash
gh project item-list 6 --owner BangSonChau --format json --limit 300
```

Với mỗi issue đang mở của repo (đã thu thập ở dưới):
- Chưa có trong project ⇒ `gh project item-add` (Status = Todo).
- Issue **đóng** ⇒ Status = **Done**.
- Issue mở, có PR mở (Draft hoặc Ready) chứa `#<số>` trong body, hoặc có branch `*/<số>-*` ⇒ **In progress**.
- Còn lại ⇒ **Todo**. Không hạ Done về trạng thái khác nếu issue đã đóng.

Chỉ gọi `gh project item-edit` khi giá trị thay đổi. Cuối báo cáo ghi: "Đồng bộ project: N item cập nhật (Todo→In progress: …)".

## Thu thập

```bash
gh run list --branch main --limit 5 --json conclusion,status,displayTitle,createdAt,url
gh pr list --state open --limit 100 --json number,title,author,isDraft,createdAt,updatedAt,statusCheckRollup,autoMergeRequest,url
gh issue list --state open --limit 200 --json number,title,assignees,labels,milestone,createdAt,updatedAt,url
gh api "repos/{owner}/{repo}/milestones?state=all" --jq '.[] | {title, open_issues, closed_issues, due_on}'
gh pr list --state merged --limit 30 --json number,title,author,mergedAt
```

Với issue đã assign mà chưa thấy PR: kiểm tra branch `git ls-remote --heads origin "*/<số>-*"` và PR có `#<số>` trong body.

## Phân loại chỗ kẹt (ngưỡng mặc định, chỉnh ở đây nếu cần)

1. **`main` CI đỏ** ⇒ luôn đứng đầu báo cáo, kèm link run và PR merge gần nhất (nghi phạm).
2. **PR Ready có CI đỏ** — không tự merge được.
3. **PR Ready, CI xanh nhưng không merge** (thường do conflict hoặc chưa bật auto-merge).
4. **PR Draft không cập nhật > 2 ngày.**
5. **Issue assign > 3 ngày chưa có branch/PR.**
6. **Issue gắn `blocked`** — kèm comment lý do mới nhất (`gh issue view <số> --comments`).
7. **Issue phụ thuộc** vào issue chưa đóng mà người nhận đang không có việc khác.

## Báo cáo

```
## Tiến độ FBus_J7 — <ngày>

🔴/🟢 main: <xanh | đỏ — link>

### Phase
Phase 1 — MVP Core: 7/12 xong (58%)   ...

### Theo người
- <tên>: đang làm #12 (PR #20 Draft, cập nhật 1 ngày trước); chờ #15
- <tên>: không có việc ← có thể giao thêm

### Kẹt
- PR #21 (CI đỏ 2 ngày) — <người>
- #14 assign 4 ngày, chưa có branch — <người>

### Đã merge 7 ngày qua
- #18 feat: ... (<người>)

### Nên làm ngay
1. ...
```

Tên người lấy từ `docs/TEAM.md` theo GitHub username. Mục "Nên làm ngay" tối đa 3 việc, xếp theo mức chặn người khác (main đỏ > PR chặn issue phụ thuộc > người đang rảnh).
