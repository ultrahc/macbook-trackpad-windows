# GitHub 分享手把手教程（零基础版）

> 专为「第一次在 GitHub 分享内容」写。每一步都有「为什么」和术语解释。
> 本地准备已完成，你只需要跟着做 **第 1~5 步**。

---

## 先搞懂：GitHub 到底是什么

打个比方：

| 概念 | 类比 | 说明 |
|---|---|---|
| **Git** | 你电脑上的「存档系统」 | 每次改动存一个档，可随时回退到任意历史版本 |
| **GitHub** | 云端的「共享硬盘 + 社交网络」 | 把你的 Git 存档同步到网上，别人能看到、能下载、能参与 |
| **仓库 Repository（repo）** | 一个项目文件夹 | 你的项目在 GitHub 上的「家」 |
| **提交 Commit** | 一个存档点 | 记录「这次改了什么」+ 谁改的 + 说明文字 |
| **推送 Push** | 把存档上传到云端 | 本地 → GitHub |
| **克隆 Clone** | 从云端下载到本地 | GitHub → 本地 |
| **分支 Branch** | 平行宇宙 | 改坏了也不影响主线 |
| **README.md** | 项目门面的说明书 | 别人打开仓库第一眼看到的 |
| **Token** | 代替密码的临时通行证 | 2021 年起 GitHub 不再接受密码推送 |

**一句话**：Git 是工具（装在你电脑上），GitHub 是网站（别人的服务器）。
你今天要做的就是——把本地已经做好的存档，**Push 到 GitHub 上新建的仓库**。

---

## 🔴 重要：你的电脑有个隐患（已帮你排除）

我检查时发现：**E 盘根目录有一个不属于你项目的 Git 仓库**，它的远端指向
`AUTOMATIC1111/stable-diffusion-webui`（一个 AI 画图项目，应该是以前装的时候留下的）。

你的项目正好是它的子文件夹。**如果直接提交，会把内容混进别人的仓库里**。

✅ 已经处理好了：在你的项目目录内建了**独立的仓库**，并复验确认：

```
仓库根 = E:/000Vibe Coding/000工具——wintogo触控板模拟macbook切换  ← 正确
远端   = 空（没有继承那个错误的远端）                              ← 正确
```

**以后养成习惯**：任何 git 操作前，先跑这两句看一眼——

```bash
git rev-parse --show-toplevel   # 看仓库根在哪
git remote -v                  # 看连着哪个云端
```

---

## 第 1 步：注册 / 登录 GitHub

打开 https://github.com

- 已有账号 → 直接登录
- 没有 → Sign up，用邮箱注册，**记住你的用户名**（下面要用）

> 建议用户名用英文小写，比如 `hugoboost`。用户名会出现在你所有仓库网址里。

---

## 第 2 步：建仓库（网页操作）

1. 登录后，点右上角 **「+」** → **New repository**

2. 填写：

| 字段 | 填什么 | 说明 |
|---|---|---|
| **Repository name** | `macbook-trackpad-windows` | 只能用英文/数字/连字符 |
| **Description** | `让 MacBook 触控板在 Windows 上获得 macOS 手势` | 可选，建议填 |
| **Public / Private** | **Public** | 公开，别人可见（你选的） |
| **Add a README file** | ❌ **不要勾** | 本地已经有了，勾了会冲突 |
| **Add .gitignore** | ❌ **不要勾** | 本地已经有了 |
| **Choose a license** | ❌ **不要勾** | 本地已经有 MIT LICENSE |

3. 点 **Create repository**

4. 页面会显示一段命令，**先别急着复制**，记住你的仓库地址：
   ```
   https://github.com/你的用户名/macbook-trackpad-windows.git
   ```

> **为什么三个框都不勾？** 因为勾了 GitHub 会先帮你生成文件，
> 而你本地已经有同名文件，推送时 Git 会报「历史不相关」的冲突。
> 建一个**完全空**的仓库最省事。

---

## 第 3 步：拿 Token（代替密码）

GitHub 从 2021 年起**不再接受账号密码推送**，必须用 Token。

1. 打开 https://github.com/settings/tokens
2. 点 **Generate new token** → **Generate new token (classic)**
3. 填写：

| 字段 | 填什么 |
|---|---|
| **Note** | `我的电脑推送用`（随便写，自己认得） |
| **Expiration** | 建议 **90 days**（到期再生成，安全） |
| **Select scopes** | ✅ 只勾 **`repo`**（这一个就够） |

4. 拉到底点 **Generate token**
5. 🔴 **立刻复制那串 `ghp_xxxxxxxxxxxx`** —— 关掉页面就再也看不到了！

> **Token 是什么？** 相当于给某个程序开的「专用钥匙」，权限范围由你勾选决定。
> 泄露了别人就能改你仓库，所以别截图发微信、别提交进代码。
> 万一泄露 → 回到同一页面点 Delete 删掉它即可。

---

## 第 4 步：告诉 Git 你是谁

Git 每次提交都会记录「谁改的」。目前你的电脑没配置过身份。

**打开终端**（在项目目录里），把下面两行的邮箱改成**你注册 GitHub 的邮箱**：

```bash
git config --global user.name "你的GitHub用户名"
git config --global user.email "你的GitHub邮箱@example.com"
```

> 为什么要和 GitHub 一致？这样 GitHub 才能把提交「算在你头上」，
> 你的主页才会显示贡献记录（那个绿色小方块墙）。
> 不想暴露真实邮箱？GitHub 设置里可开「Keep my email addresses private」，
> 它会给你一个 `xxx@users.noreply.github.com` 的假邮箱，用那个。

### 修正已有的那次提交

我之前用临时身份提交了一次，改完身份后要把它「改回你名下」：

```bash
git commit --amend --reset-author --no-edit
```

> `--amend` = 修改上一次提交；`--reset-author` = 换成当前配置的身份；
> `--no-edit` = 不改提交说明文字。
> （因为还没推送过，改历史是安全的。）

---

## 第 5 步：连接并推送

### 5.1 关联远端仓库

```bash
git remote add origin https://github.com/你的用户名/macbook-trackpad-windows.git
```

> `origin` 是远端仓库的**别名**，业界惯例就叫 origin（=「源头」）。
> 检查一下：`git remote -v` 应该显示两行 fetch / push。

### 5.2 推送

```bash
git push -u origin main
```

- 第一次会弹窗问账号密码：
  - **Username** → 你的 GitHub 用户名
  - **Password** → 🔴 **粘贴第 3 步的 Token**，不是你的登录密码！
- `-u` = 记住这次配对，以后只需 `git push` 就行

> **Windows 提示**：如果粘贴后没反应，是正常的（Token 不回显），直接回车。
> 登录成功后会存进 Windows 凭据管理器，下次不用再输。

### 5.3 验证

刷新 GitHub 仓库页面，应该看到 **41 个文件**、`README.md` 渲染成漂亮首页。

🎉 到这一步就完成了。

---

## 以后怎么更新（日常流程）

改完代码后，三句话：

```bash
git add .                      # 1. 把改动放进「待提交区」
git commit -m "修了什么"        # 2. 存档，附一句说明
git push                       # 3. 上传到 GitHub
```

| 术语 | 通俗讲 |
|---|---|
| `git add` | 挑选要存档的文件（像把文件放进纸箱） |
| `git status` | 看当前有哪些改动、哪些还没存档 |
| `git commit` | 给纸箱封箱 + 贴标签（写说明） |
| `git push` | 把封好的箱子寄到云端 |
| `git log` | 翻看所有历史存档 |
| `git diff` | 看这次和上次具体差了哪几行 |

### 提交说明怎么写

```bash
git commit -m "fix: 修复四指手势在 Win10 失效"
git commit -m "feat: 新增配置导入功能"
git commit -m "docs: 补充安装失败排查步骤"
```

> **术语补完**：这是 **Conventional Commits** 约定，用 `feat:`（新功能）、
> `fix:`（修 bug）、`docs:`（文档）、`refactor:`（重构）当开头。
> 好处是以后能用工具自动生成更新日志。个人项目不强制，但养成习惯很加分。

---

## 常见问题

### 推送报错 `Authentication failed`

99% 是**密码填成了登录密码**。必须填 Token（`ghp_` 开头那串）。

### 推送报错 `rejected ... non-fast-forward`

GitHub 上有本地没有的改动。执行：

```bash
git pull origin main --rebase
git push
```

### 不小心把敏感文件提交了

```bash
git rm --cached 文件名    # 从 Git 追踪里移除，但保留本地文件
```

然后**立刻**去改密码 / 删 Token —— 因为历史记录里还留着，移除只是不再跟踪。

### 想撤销还没推送的提交

```bash
git reset --soft HEAD~1    # 撤销提交，但改动都还在
```

### 59MB 的 exe 怎么办

GitHub 单文件上限 100MB，虽然没超，但**不建议放进仓库**（每次改动都要传 59MB）。
推荐做法：把 exe 传到 **Release 附件**——

1. 仓库页面右侧 **Releases** → **Create a new release**
2. Tag 填 `v1.0.0`，标题填 `v1.0.0 首个版本`
3. 下方 **Attach binaries** 处把 `TrackpadGUI.exe` 拖进去
4. 点 **Publish release**

别人就能在 Release 页面直接下载，不用编译。

> **术语补完**：**Release**（发行版）= 给某个版本打的「正式快照」，
> 用来挂成品安装包。**Tag**（标签）= 给某次提交起的永久名字，比如 `v1.0.0`，
> 方便以后随时找回这个版本的代码。

---

## 本次上传内容清单（41 个文件）

| 类别 | 文件 | 上传 |
|---|---|---|
| 核心源码 | `TrackpadGUI/*.cs`（3 个）、`IconGen/Program.cs` | ✅ |
| 脚本 | `Install.bat`、`Uninstall.bat`、`rollback.bat`、`fetch-driver.bat`、`install.ps1`、`rollback.ps1` | ✅ |
| 图标 | `assets/*.png`（12 个）、`assets/*.ico`（2 个）、`assets/design-philosophy.md` | ✅ |
| 探针 | `probe/*.py`（6 个） | ✅ |
| 文档 | `README.md`、`THIRD_PARTY_LICENSES.md`、`LICENSE` | ✅ |
| 配置 | `.gitignore`、`.gitattributes`、`*.csproj`、`app.manifest` | ✅ |
| 第三方驱动 | `driver_pkg/`（7MB，MIT/GPLv2） | ❌ 由 `fetch-driver.bat` 下载 |
| 编译产物 | `TrackpadGUI/publish/`（59MB exe） | ❌ 建议传 Release 附件 |
| 本机数据 | `backup/`（含 Apple 版权驱动 + 机器指纹） | ❌ 永久排除 |
| 会话数据 | `.workbuddy/` | ❌ 永久排除 |

---

## 一页速查

```bash
# 一次性准备
git config --global user.name "你的用户名"
git config --global user.email "你的邮箱"
git commit --amend --reset-author --no-edit
git remote add origin https://github.com/你的用户名/macbook-trackpad-windows.git
git push -u origin main

# 日常更新
git add .
git commit -m "说明"
git push

# 状态检查
git status                      # 当前改动
git log --oneline               # 提交历史
git remote -v                   # 连着哪个远端
git rev-parse --show-toplevel   # 仓库根在哪（避坑必看）
```
