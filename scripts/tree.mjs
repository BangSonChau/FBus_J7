// Sinh docs/TREE.md từ danh sách file của git. Chạy ở gốc repo sau `git add`: `node scripts/tree.mjs`
// CI chạy `node scripts/tree.mjs --check` và báo lỗi nếu docs/TREE.md lệch với repo.
import { execSync } from 'node:child_process'
import { existsSync, readFileSync, writeFileSync } from 'node:fs'

const OUT = 'docs/TREE.md'
const COLLAPSE = ['open-sdlc-skills'] // bộ skill tham khảo, không phải code dự án — chỉ hiện tên thư mục
const SKIP = /(^|\/)package-lock\.json$/

// Chỉ file đã git add — file nháp chưa add trên máy không lọt vào cây (CI chỉ thấy file đã commit).
const listed = execSync('git ls-files', { encoding: 'utf8' })
const files = [...new Set([...listed.split('\n'), OUT])].filter(
  (f) => f && !SKIP.test(f) && (f === OUT || existsSync(f)),
)

const tree = {}
for (const f of files) {
  const top = f.split('/')[0]
  const parts = COLLAPSE.includes(top) ? [top + '/'] : f.split('/')
  let node = tree
  parts.forEach((p, i) => {
    if (p === '.gitkeep') return // giữ thư mục rỗng, ẩn file .gitkeep
    node = node[i < parts.length - 1 ? p + '/' : p] ??= {}
  })
}

const byDirThenName = (a, b) => b.endsWith('/') - a.endsWith('/') || (a < b ? -1 : a > b ? 1 : 0)
const lines = ['.']
const walk = (node, prefix) => {
  const keys = Object.keys(node).sort(byDirThenName)
  keys.forEach((key, i) => {
    const last = i === keys.length - 1
    lines.push(prefix + (last ? '└── ' : '├── ') + key)
    walk(node[key], prefix + (last ? '    ' : '│   '))
  })
}
walk(tree, '')

const content = `# TREE — Cây thư mục (tự sinh, không sửa tay)

> Sinh bằng \`node scripts/tree.mjs\` từ gốc repo; CI báo lỗi nếu file này lệch với repo.
> Ý nghĩa từng thư mục / lớp: [\`CONVENTIONS.md\`](CONVENTIONS.md) §1. Thư mục kết thúc bằng \`/\`.

\`\`\`text
${lines.join('\n')}
\`\`\`
`

if (process.argv.includes('--check')) {
  const current = existsSync(OUT) ? readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') : ''
  if (current !== content) {
    console.error(`${OUT} đã cũ. Ở gốc repo chạy: git add -A && node scripts/tree.mjs — rồi commit ${OUT}.`)
    process.exit(1)
  }
  console.log(`${OUT} khớp với repo.`)
} else {
  writeFileSync(OUT, content)
  console.log(`Đã ghi ${OUT} (${files.length} file).`)
}
