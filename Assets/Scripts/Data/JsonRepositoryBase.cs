using System;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using UnityEngine;

namespace DesktopSchedule.Data
{
    /// <summary>
    /// Core Book(일정·할 일·메모)을 감싸 PC 로컬 파일에 저장하는 저장소의 공통 부분. CocoaLib SaveManager(기본은 persistentDataPath/saves 의 파일)를 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 읽어 오기, 바뀔 때마다 바로 기록하기, 읽기 전용 규칙, 백업용 깊은 복사(Export)·통째로 바꾸기(Replace)를 맡습니다.
    /// 목록 로직은 Book 이 맡고, 하위 클래스 생성자는 Book 을 만들고 Reload 를 부른 뒤 Book.Changed 에 OnBookChanged 를 잇고, 나머지는 Book 메서드로 이어 줍니다.
    /// </para>
    /// <para>
    /// 파일이 없으면(처음 실행) 빈 목록으로 시작합니다. 파일은 있는데 읽지 못했으면(손상, 더 새 버전) 빈 목록으로 덮어쓰지 않도록
    /// 읽기 전용이 되어 추가·수정·삭제를 거절합니다. LoadStatus 로 확인해 사용자에게 알립니다.
    /// </para>
    /// </remarks>
    /// <typeparam name="TData">Book 의 저장 형식(JsonUtility 로 직렬화).</typeparam>
    public abstract class JsonRepositoryBase<TData> where TData : class, new()
    {
        #region Fields

        private readonly SaveManager _saveManager;
        private readonly string _saveKey;
        private readonly string _logTag;
        private readonly string _itemName;
        private SaveStatus _loadStatus;

        #endregion

        #region Events

        public event Action Changed;

        #endregion

        #region Properties

        /// <summary>시작할 때 읽어 온 결과. Success 또는 NotFound 가 아니면 읽기 전용입니다.</summary>
        public SaveStatus LoadStatus
        {
            get { return _loadStatus; }
        }

        /// <summary>파일을 읽지 못해 추가·수정·삭제를 막은 상태인지.</summary>
        public bool IsReadOnly
        {
            get { return _loadStatus != SaveStatus.Success && _loadStatus != SaveStatus.NotFound; }
        }

        /// <summary>Book 의 저장할 내용(SaveData).</summary>
        protected abstract TData BookData { get; }

        /// <summary>Book 의 항목 수(읽은 뒤 기록용).</summary>
        protected abstract int BookCount { get; }

        #endregion

        #region Initialization

        /// <param name="saveManager">저장에 쓸 SaveManager. null 이면 SaveManager.Default(파일 저장).</param>
        /// <param name="saveKey">저장 키. 파일 이름이 되므로 문자, 숫자, '_', '-', '.' 만 씁니다.</param>
        /// <param name="logTag">기록 머리. 예: "Memo" → "[Memo] …"</param>
        /// <param name="itemName">기록에 쓸 항목 이름. 예: "메모"</param>
        protected JsonRepositoryBase(SaveManager saveManager, string saveKey, string logTag, string itemName)
        {
            _saveManager = saveManager ?? SaveManager.Default;
            _saveKey = saveKey;
            _logTag = logTag;
            _itemName = itemName;
        }

        #endregion

        #region Public API

        /// <summary>파일에서 다시 읽습니다. 읽은 뒤 Changed 를 보냅니다.</summary>
        public void Reload()
        {
            LoadResult<TData> result = _saveManager.Load<TData>(_saveKey);
            _loadStatus = result.Status;

            if (result.IsSuccess)
            {
                LoadBook(result.Value);
                Log.Info($"[{_logTag}] {_itemName} {BookCount}개를 읽었다.");
            }
            else
            {
                LoadBook(null);
                if (IsReadOnly)
                {
                    Log.Error($"[{_logTag}] {_itemName} 파일을 읽지 못했다({_loadStatus}). 덮어쓰지 않도록 읽기 전용으로 시작한다.");
                }
            }

            Changed?.Invoke();
        }

        /// <summary>지금 내용의 깊은 복사본. 백업에 씁니다.</summary>
        public TData Export()
        {
            return DeepCopy(BookData);
        }

        /// <summary>
        /// 내용을 통째로 바꾸고 바로 기록합니다(백업 되돌리기). 읽기 전용 상태도 풀립니다.
        /// </summary>
        /// <returns>기록했는지. 실패하면 메모리 내용만 바뀐 상태입니다.</returns>
        public bool Replace(TData data)
        {
            TData copy = DeepCopy(data ?? new TData());
            PrepareReplace(copy);
            LoadBook(copy);
            _loadStatus = SaveStatus.Success;
            SaveResult result = _saveManager.Save(_saveKey, BookData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[{_logTag}] 되돌린 내용을 저장하지 못했다({result.Status}).");
            }

            Changed?.Invoke();
            return result.IsSuccess;
        }

        #endregion

        #region Protected Methods

        /// <summary>Book 을 저장된 내용으로 바꿉니다(Book.Load). null 이면 빈 목록.</summary>
        protected abstract void LoadBook(TData data);

        /// <summary>Replace 가 Book 에 넣기 전에 복사본을 고칠 기회. 기본은 아무것도 안 함.</summary>
        protected virtual void PrepareReplace(TData copy)
        {
        }

        /// <summary>읽기 전용이면 경고를 남기고 true. 변경 메서드 앞에서 부릅니다.</summary>
        protected bool RejectIfReadOnly()
        {
            if (IsReadOnly)
            {
                Log.Warning($"[{_logTag}] {_itemName} 파일을 읽지 못한 상태({_loadStatus})라 변경을 저장하지 않는다.");
                return true;
            }

            return false;
        }

        /// <summary>Book.Changed 처리기. 바로 기록하고 Changed 를 보냅니다.</summary>
        protected void OnBookChanged()
        {
            SaveResult result = _saveManager.Save(_saveKey, BookData);
            if (result.IsSuccess == false)
            {
                Log.Error($"[{_logTag}] {_itemName} 저장 실패({result.Status}).");
            }

            Changed?.Invoke();
        }

        #endregion

        #region Private Helpers

        private static TData DeepCopy(TData data)
        {
            return JsonUtility.FromJson<TData>(JsonUtility.ToJson(data));
        }

        #endregion
    }
}
